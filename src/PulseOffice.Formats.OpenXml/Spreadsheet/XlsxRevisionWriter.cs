using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Values;
using Book = PulseOffice.Sheets.Workbook;
using CellValue = PulseOffice.Sheets.Values.CellValue;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxRevisionWriter
{
    private const string UnknownAuthor = "Unknown";
    private const string DateFormat = "yyyy-MM-ddTHH:mm:ss";
    private readonly XNamespace _main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private readonly XNamespace _relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private readonly OoxmlTextEscape _escape = new();
    private readonly XlsxFormulaSyntax _formulas = new();
    private readonly XlsxChangeHistoryPart _history = new();

    private sealed record Session(string Author, DateTime At)
    {
        public List<XElement> Revisions { get; } = [];

        public List<uint> Reviewed { get; } = [];

        public uint First { get; set; }

        public uint Last { get; set; }
    }

    public bool Holds(ChangeLog log) => log.Changes.Count > 0 || log.IsRecording || log.IsProtected || !log.ShowChanges;

    public void Write(WorkbookPart workbookPart, Book workbook)
    {
        var log = workbook.Changes;
        if (!Holds(log)) return;
        if (workbookPart.WorksheetParts.Any(part => part.TableDefinitionParts.Any()) || log.Changes.Count == 0 && !log.IsRecording)
        {
            _history.Write(workbookPart, _history.Build(log, null, new Dictionary<string, uint>()));
            return;
        }

        var ids = (workbookPart.Workbook?.Sheets?.Elements<Sheet>() ?? []).Select(sheet => sheet.SheetId?.Value ?? 0).ToList();
        var numbers = new Dictionary<string, uint>(StringComparer.Ordinal);
        var sessions = Sessions(log.Changes, ids, numbers);
        var content = _history.Build(log, null, numbers).ToString(SaveOptions.DisableFormatting);
        var guids = sessions.Select((_, index) => Identifier(content, index)).ToList();

        var headerPart = workbookPart.AddNewPart<WorkbookRevisionHeaderPart>();
        var headers = new XElement(_main + "headers",
            new XAttribute(XNamespace.Xmlns + "r", _relationships.NamespaceName),
            new XAttribute("guid", guids[^1]), new XAttribute("lastGuid", guids[^1]),
            new XAttribute("diskRevisions", "1"),
            new XAttribute("trackRevisions", log.IsRecording ? "1" : "0"),
            new XAttribute("revisionId", Integer(sessions.Max(session => session.Last))),
            new XAttribute("version", Integer(sessions.Count)),
            log.IsProtected ? new XAttribute("protected", "1") : null);
        for (var index = 0; index < sessions.Count; index++)
        {
            var session = sessions[index];
            var logPart = headerPart.AddNewPart<WorkbookRevisionLogPart>();
            Save(logPart, new XElement(_main + "revisions", new XAttribute(XNamespace.Xmlns + "r", _relationships.NamespaceName), session.Revisions));
            headers.Add(new XElement(_main + "header",
                new XAttribute("guid", guids[index]),
                new XAttribute("dateTime", session.At.ToString(DateFormat, CultureInfo.InvariantCulture)),
                new XAttribute("maxSheetId", Integer(ids.DefaultIfEmpty(0u).Max() + 1)),
                new XAttribute("userName", _escape.Encode(session.Author)),
                new XAttribute(_relationships + "id", headerPart.GetIdOfPart(logPart)),
                session.Revisions.Count > 0 ? new XAttribute("minRId", Integer(session.First)) : null,
                session.Revisions.Count > 0 ? new XAttribute("maxRId", Integer(session.Last)) : null,
                new XElement(_main + "sheetIdMap", new XAttribute("count", Integer(ids.Count)), ids.Select(id => new XElement(_main + "sheetId", new XAttribute("val", Integer(id))))),
                session.Reviewed.Count == 0 ? null : new XElement(_main + "reviewedList", new XAttribute("count", Integer(session.Reviewed.Count)),
                    session.Reviewed.Select(id => new XElement(_main + "reviewed", new XAttribute("rId", Integer(id)))))));
        }
        Save(headerPart, headers);
        Save(workbookPart.AddNewPart<WorkbookUserDataPart>(), new XElement(_main + "users", new XAttribute("count", "0")));
        _history.Write(workbookPart, _history.Build(log, guids[^1], numbers));
    }

    private List<Session> Sessions(IReadOnlyList<TrackedChange> changes, List<uint> ids, Dictionary<string, uint> numbers)
    {
        var sessions = new List<Session>();
        var next = 1u;
        void Add(Session session, XElement revision)
        {
            if (session.Revisions.Count == 0) session.First = next;
            session.Last = next++;
            session.Revisions.Add(revision);
        }

        foreach (var change in changes.Where(change => change.SheetIndex >= 0 && change.SheetIndex < ids.Count))
        {
            var author = change.Author is { Length: > 0 } name ? name : UnknownAuthor;
            var local = change.At.LocalDateTime;
            var at = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second, DateTimeKind.Unspecified);
            if (sessions.Count == 0 || sessions[^1].Author != author || Minute(sessions[^1].At) != Minute(at))
                sessions.Add(new Session(author, at));
            numbers[change.Id] = next;
            Add(sessions[^1], Revision(next, ids[change.SheetIndex], change.Address.ToString(), (change.Before, change.FormulaBefore), (change.After, change.FormulaAfter), false));
        }
        if (sessions.Count == 0) sessions.Add(new Session(UnknownAuthor, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)));

        var resolved = changes.Where(change => change.State != ChangeState.Pending && numbers.ContainsKey(change.Id)).ToList();
        if (resolved.Count == 0) return sessions;
        var review = new Session(sessions[^1].Author, sessions[^1].At);
        review.Last = next - 1;
        review.Reviewed.AddRange(resolved.Select(change => numbers[change.Id]));
        foreach (var change in resolved.Where(change => change.State == ChangeState.Rejected).Reverse())
            Add(review, Revision(next, ids[change.SheetIndex], change.Address.ToString(), (change.After, change.FormulaAfter), (change.Before, change.FormulaBefore), true));
        sessions.Add(review);
        return sessions;
    }

    private long Minute(DateTime moment) => moment.Ticks / TimeSpan.TicksPerMinute;

    private XElement Revision(uint number, uint sheet, string address, (CellValue Value, string? Formula) before, (CellValue Value, string? Formula) after, bool undone) =>
        new(_main + "rcc",
            new XAttribute("rId", Integer(number)),
            undone ? new XAttribute("ua", "1") : null,
            new XAttribute("sId", Integer(sheet)),
            before.Value.Kind == ValueKind.Empty && before.Formula is null ? null : Cell("oc", address, before.Value, before.Formula),
            Cell("nc", address, after.Value, after.Formula));

    private XElement Cell(string name, string address, CellValue value, string? formula)
    {
        var cell = new XElement(_main + name, new XAttribute("r", address));
        if (formula is { Length: > 0 })
        {
            cell.Add(new XElement(_main + "f", _formulas.ToOpenXml(formula)));
            if (value.Kind == ValueKind.Text) cell.Add(new XAttribute("t", "str"), new XElement(_main + "v", _escape.Encode(value.AsText())));
        }
        switch (value.Kind)
        {
            case ValueKind.Number when double.IsFinite(value.AsNumber()):
                cell.Add(new XElement(_main + "v", value.AsNumber().ToString("R", CultureInfo.InvariantCulture)));
                break;
            case ValueKind.Boolean:
                cell.Add(new XAttribute("t", "b"), new XElement(_main + "v", value.AsBoolean() ? "1" : "0"));
                break;
            case ValueKind.Error:
                cell.Add(new XAttribute("t", "e"), new XElement(_main + "v", value.ErrorText));
                break;
            case ValueKind.Text when formula is not { Length: > 0 }:
                cell.Add(new XAttribute("t", "inlineStr"), new XElement(_main + "is",
                    new XElement(_main + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), _escape.Encode(value.AsText()))));
                break;
        }
        return cell;
    }

    private string Identifier(string content, int index) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(index.ToString(CultureInfo.InvariantCulture) + content)).AsSpan(0, 16)).ToString("B").ToUpperInvariant();

    private string Integer(long value) => value.ToString(CultureInfo.InvariantCulture);

    private void Save(OpenXmlPart part, XElement root)
    {
        using var stream = part.GetStream(FileMode.Create, FileAccess.Write);
        new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root).Save(stream, SaveOptions.DisableFormatting);
    }
}
