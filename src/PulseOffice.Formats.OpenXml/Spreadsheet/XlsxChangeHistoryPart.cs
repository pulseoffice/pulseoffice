using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Book = PulseOffice.Sheets.Workbook;

namespace PulseOffice.Formats.OpenXml;

internal sealed record XlsxStoredHistory(string? Guid, IReadOnlyList<(uint? Revision, TrackedChange Change)> Changes, bool Recording, bool Shown, bool Protected, string? Hash);

internal sealed class XlsxChangeHistoryPart
{
    private readonly XNamespace _history = "urn:pulseoffice:change-history";
    private readonly OoxmlTextEscape _escape = new();
    private readonly XlsxCellCodec _cells = new();
    private readonly TokenMap<ChangeState> _states = new(ChangeState.Pending, "pending",
        (ChangeState.Pending, "pending"), (ChangeState.Accepted, "accepted"), (ChangeState.Rejected, "rejected"));

    public XDocument Build(ChangeLog log, string? guid, IReadOnlyDictionary<string, uint> revisions) => new(
        new XElement(_history + "changes",
            guid is null ? null : new XAttribute("guid", guid),
            new XAttribute("recording", log.IsRecording),
            new XAttribute("shown", log.ShowChanges),
            new XAttribute("protected", log.IsProtected),
            log.ProtectionHash is { } hash ? new XAttribute("key", hash) : null,
            log.Changes.Select(change => Element(change, revisions.TryGetValue(change.Id, out var revision) ? revision : null))));

    public void Write(WorkbookPart workbookPart, XDocument history)
    {
        var part = workbookPart.AddNewPart<CustomXmlPart>("application/xml", null);
        using var stream = part.GetStream(FileMode.Create, FileAccess.Write);
        history.Save(stream);
    }

    public XlsxStoredHistory? Read(WorkbookPart workbookPart, Book workbook)
    {
        foreach (var part in workbookPart.CustomXmlParts)
        {
            if (Load(part) is not { } root || root.Name != _history + "changes") continue;
            return new XlsxStoredHistory(
                (string?)root.Attribute("guid"),
                [.. root.Elements(_history + "change").Select(element => (Revision(element), Change: Change(element, workbook))).Where(entry => entry.Change is not null).Select(entry => (entry.Item1, entry.Change!))],
                Flag(root, "recording"), Flag(root, "shown"), Flag(root, "protected"), (string?)root.Attribute("key"));
        }
        return null;
    }

    private XElement? Load(OpenXmlPart part)
    {
        try
        {
            using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return reader.MoveToContent() == XmlNodeType.Element && reader.NamespaceURI == _history.NamespaceName ? (XElement)XNode.ReadFrom(reader) : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private bool Flag(XElement element, string name) => (string?)element.Attribute(name) == "true";

    private uint? Revision(XElement element) =>
        uint.TryParse((string?)element.Attribute("revision"), NumberStyles.None, CultureInfo.InvariantCulture, out var revision) ? revision : null;

    private XElement Element(TrackedChange change, uint? revision) => new(_history + "change",
        new XAttribute("id", change.Id),
        revision is { } number ? new XAttribute("revision", number) : null,
        new XAttribute("sheet", change.SheetIndex),
        new XAttribute("cell", change.Address.ToString()),
        new XAttribute("state", _states.Token(change.State)),
        new XAttribute("at", change.At.ToString("O", CultureInfo.InvariantCulture)),
        change.Author is { } author ? new XAttribute("author", _escape.Encode(author)) : null,
        change.Comment is { } comment ? new XElement(_history + "comment", _escape.Encode(comment)) : null,
        Side("before", change.Before, change.FormulaBefore),
        Side("after", change.After, change.FormulaAfter));

    private XElement? Side(string name, CellValue value, string? formula)
    {
        if (value.Kind == ValueKind.Empty && formula is null) return null;
        var (type, text) = value.Kind switch
        {
            ValueKind.Number => ("n", value.AsNumber().ToString("R", CultureInfo.InvariantCulture)),
            ValueKind.Boolean => ("b", value.AsBoolean() ? "1" : "0"),
            ValueKind.Error => ("e", value.ErrorText),
            ValueKind.Text => ("s", _escape.Encode(value.AsText())),
            _ => ("z", string.Empty),
        };
        return new XElement(_history + name, new XAttribute("t", type),
            formula is null ? null : new XAttribute("f", _escape.Encode(formula)),
            new XAttribute(XNamespace.Xml + "space", "preserve"), text);
    }

    private TrackedChange? Change(XElement element, Book workbook)
    {
        if (!int.TryParse((string?)element.Attribute("sheet"), NumberStyles.None, CultureInfo.InvariantCulture, out var sheet) || sheet >= workbook.Sheets.Count
            || !CellAddress.TryParseA1((string?)element.Attribute("cell") ?? string.Empty, out var address)
            || !DateTimeOffset.TryParse((string?)element.Attribute("at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)) return null;
        var before = element.Element(_history + "before");
        var after = element.Element(_history + "after");
        return new TrackedChange
        {
            Id = (string?)element.Attribute("id") is { Length: > 0 } id ? id : Guid.NewGuid().ToString("N"),
            SheetIndex = sheet,
            Address = address,
            Before = Value(before),
            After = Value(after),
            FormulaBefore = Formula(before),
            FormulaAfter = Formula(after),
            Author = (string?)element.Attribute("author") is { } author ? _escape.Decode(author) : null,
            At = at,
            State = _states.Value((string?)element.Attribute("state")),
            Comment = element.Element(_history + "comment")?.Value is { Length: > 0 } comment ? _escape.Decode(comment) : null,
        };
    }

    private string? Formula(XElement? side) => (string?)side?.Attribute("f") is { } formula ? _escape.Decode(formula) : null;

    private CellValue Value(XElement? side) => (string?)side?.Attribute("t") switch
    {
        "n" when double.TryParse(side!.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => CellValue.Number(number),
        "b" => CellValue.Boolean(side!.Value == "1"),
        "e" => _cells.ErrorValue(side!.Value),
        "s" => CellValue.Text(_escape.Decode(side!.Value)),
        _ => CellValue.Empty,
    };
}
