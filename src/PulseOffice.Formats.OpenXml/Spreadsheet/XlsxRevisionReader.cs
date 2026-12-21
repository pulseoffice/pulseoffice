using System.Globalization;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Book = PulseOffice.Sheets.Workbook;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using ValueKind = PulseOffice.Sheets.Values.ValueKind;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxRevisionReader
{
    private readonly XNamespace _main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly XNamespace _relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private readonly XlsxCellCodec _cells = new();

    private readonly XlsxFormulaSyntax _formulas = new();

    private readonly RecordedMoments _moments = new();

    private readonly OoxmlTextEscape _escape = new();

    private readonly XlsxChangeHistoryPart _history = new();

    private sealed record Entry(uint? Revision, TrackedChange Change);

    public int Read(WorkbookPart workbookPart, Book workbook)
    {
        var stored = _history.Read(workbookPart, workbook);
        var headerPart = workbookPart.WorkbookRevisionHeaderPart;
        var root = headerPart is null ? null : Load(headerPart)?.Root;
        if (stored is not null && (root is null ? stored.Guid is null : stored.Guid is not null && stored.Guid == (string?)root.Attribute("lastGuid")))
        {
            Settle(workbook.Changes, stored.Recording, stored.Protected, stored);
            workbook.Changes.Import(stored.Changes.Select(entry => entry.Change));
            return stored.Changes.Count;
        }
        if (root is null) return 0;

        var entries = Native(headerPart!, root, SheetIndices(workbookPart, workbook), workbook);
        Settle(workbook.Changes, (string?)root.Attribute("trackRevisions") is not ("0" or "false"), (string?)root.Attribute("protected") is "1" or "true", stored);
        workbook.Changes.Import(entries.Select(entry => Annotated(entry, stored)));
        return entries.Count;
    }

    private void Settle(ChangeLog log, bool recording, bool isProtected, XlsxStoredHistory? stored)
    {
        log.IsRecording = recording;
        log.IsProtected = isProtected;
        log.ProtectionHash = isProtected ? stored?.Hash : null;
        log.ShowChanges = stored?.Shown ?? true;
    }

    private TrackedChange Annotated(Entry entry, XlsxStoredHistory? stored) =>
        stored?.Changes.FirstOrDefault(known => known.Revision is { } revision && revision == entry.Revision
            && known.Change.SheetIndex == entry.Change.SheetIndex && known.Change.Before.Equals(entry.Change.Before) && known.Change.After.Equals(entry.Change.After)) is { Change: { } same }
            ? entry.Change with { Id = same.Id, Comment = same.Comment, At = same.At, Author = same.Author }
            : entry.Change;

    private List<Entry> Native(WorkbookRevisionHeaderPart headerPart, XElement root, IReadOnlyDictionary<uint, int> sheets, Book workbook)
    {
        var entries = new List<Entry>();
        var reviewed = new HashSet<uint>();
        foreach (var header in root.Elements(_main + "header"))
        {
            foreach (var review in header.Element(_main + "reviewedList")?.Elements(_main + "reviewed") ?? [])
                if (Number(review, "rId") is { } done) reviewed.Add(done);
            if ((string?)header.Attribute(_relationships + "id") is not { Length: > 0 } id
                || !headerPart.TryGetPartById(id, out var logPart)
                || Load(logPart)?.Root is not { } log) continue;
            var author = (string?)header.Attribute("userName") is { Length: > 0 } name ? _escape.Decode(name) : null;
            var at = _moments.Read((string?)header.Attribute("dateTime")) ?? DateTimeOffset.Now;
            foreach (var revision in log.Elements())
            {
                if (revision.Name == _main + "rrc") Shift(revision, sheets, entries);
                else if (revision.Name == _main + "rm") Move(revision, sheets, entries);
                else if (revision.Name == _main + "rcc" && Change(revision, sheets, author, at) is { } tracked)
                {
                    if (Flag(revision, "ua") && Undone(entries, tracked) is var undone and >= 0)
                        entries[undone] = entries[undone] with { Change = entries[undone].Change with { State = ChangeState.Rejected } };
                    else entries.Add(new Entry(Number(revision, "rId"), tracked));
                }
            }
        }
        return [.. entries.Select(entry => entry with { Change = Completed(entry, reviewed, entries, workbook) })];
    }

    private TrackedChange Completed(Entry entry, HashSet<uint> reviewed, List<Entry> entries, Book workbook)
    {
        var change = entry.Change;
        if (change.State == ChangeState.Pending && entry.Revision is { } revision && reviewed.Contains(revision)) change = change with { State = ChangeState.Accepted };
        if (change.FormulaAfter is null || change.After.Kind != ValueKind.Empty || entries.Last(other => other.Change.SheetIndex == change.SheetIndex && other.Change.Address == change.Address) != entry) return change;
        var current = workbook.Sheets[change.SheetIndex][change.Address];
        return current.Formula == change.FormulaAfter ? change with { After = current.Value } : change;
    }

    private int Undone(List<Entry> entries, TrackedChange reversal) =>
        entries.FindLastIndex(entry => entry.Change.State == ChangeState.Pending && entry.Change.SheetIndex == reversal.SheetIndex && entry.Change.Address == reversal.Address
            && (entry.Change.FormulaBefore ?? string.Empty) == (reversal.FormulaAfter ?? string.Empty) && (reversal.FormulaAfter is not null || entry.Change.Before.Equals(reversal.After)));

    private void Shift(XElement revision, IReadOnlyDictionary<uint, int> sheets, List<Entry> entries)
    {
        if (Sheet(revision, "sId", sheets) is not { } sheet || Range(revision, "ref") is not { } range || Flag(revision, "eol")) return;
        Relocate(entries, (at, address) => at != sheet ? (at, address) : (string?)revision.Attribute("action") switch
        {
            "insertRow" => address.Row < range.Start.Row ? (at, address) : (at, new CellAddress(address.Row + range.RowCount, address.Column)),
            "insertCol" => address.Column < range.Start.Column ? (at, address) : (at, new CellAddress(address.Row, address.Column + range.ColumnCount)),
            "deleteRow" => range.Contains(address) ? null : address.Row < range.Start.Row ? (at, address) : (at, new CellAddress(address.Row - range.RowCount, address.Column)),
            "deleteCol" => range.Contains(address) ? null : address.Column < range.Start.Column ? (at, address) : (at, new CellAddress(address.Row, address.Column - range.ColumnCount)),
            _ => (at, address),
        });
    }

    private void Move(XElement revision, IReadOnlyDictionary<uint, int> sheets, List<Entry> entries)
    {
        if (Sheet(revision, "sheetId", sheets) is not { } sheet || Range(revision, "source") is not { } source || Range(revision, "destination") is not { } target) return;
        var from = revision.Attribute("sourceSheetId") is null ? sheet : Sheet(revision, "sourceSheetId", sheets) ?? sheet;
        Relocate(entries, (at, address) => at == from && source.Contains(address)
            ? (sheet, new CellAddress(address.Row - source.Start.Row + target.Start.Row, address.Column - source.Start.Column + target.Start.Column))
            : (at, address));
    }

    private void Relocate(List<Entry> entries, Func<int, CellAddress, (int Sheet, CellAddress Address)?> move)
    {
        for (var index = entries.Count - 1; index >= 0; index--)
        {
            var change = entries[index].Change;
            if (move(change.SheetIndex, change.Address) is not { } moved || !moved.Address.IsValid) entries.RemoveAt(index);
            else if (moved != (change.SheetIndex, change.Address)) entries[index] = entries[index] with { Change = change with { SheetIndex = moved.Sheet, Address = moved.Address } };
        }
    }

    private int? Sheet(XElement revision, string name, IReadOnlyDictionary<uint, int> sheets) =>
        Number(revision, name) is { } id && sheets.TryGetValue(id, out var index) ? index : null;

    private CellRange? Range(XElement revision, string name) =>
        (string?)revision.Attribute(name) is { } text && CellRange.TryParseA1(text, out var range) ? range : null;

    private uint? Number(XElement element, string name) =>
        uint.TryParse((string?)element.Attribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private bool Flag(XElement element, string name) => (string?)element.Attribute(name) is "1" or "true";

    private TrackedChange? Change(XElement change, IReadOnlyDictionary<uint, int> sheets, string? author, DateTimeOffset at)
    {
        if (Sheet(change, "sId", sheets) is not { } sheetIndex) return null;
        var after = change.Element(_main + "nc");
        var before = change.Element(_main + "oc");
        if ((string?)(after ?? before)?.Attribute("r") is not { } reference || !CellAddress.TryParseA1(reference, out var address)) return null;
        return new TrackedChange
        {
            Id = (string?)change.Attribute("rId") is { Length: > 0 } revision ? "xlsx-" + revision : Guid.NewGuid().ToString("N"),
            SheetIndex = sheetIndex,
            Address = address,
            Before = before is null ? CellValue.Empty : Value(before),
            After = after is null ? CellValue.Empty : Value(after),
            FormulaBefore = Formula(before),
            FormulaAfter = Formula(after),
            Author = author,
            At = at,
        };
    }

    private CellValue Value(XElement cell)
    {
        var type = (string?)cell.Attribute("t");
        var text = cell.Element(_main + "v")?.Value;
        return type switch
        {
            "inlineStr" => CellValue.Text(_escape.Decode(string.Concat(cell.Element(_main + "is")?.Descendants(_main + "t").Select(run => run.Value) ?? []))),
            "str" or "s" => text is null ? CellValue.Empty : CellValue.Text(_escape.Decode(text)),
            "b" => CellValue.Boolean(text is "1" or "true"),
            "e" => _cells.ErrorValue(text),
            _ => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? CellValue.Number(number) : CellValue.Empty,
        };
    }

    private string? Formula(XElement? cell) =>
        cell?.Element(_main + "f")?.Value is { Length: > 0 } formula ? _formulas.ToInternal(formula) : null;

    private Dictionary<uint, int> SheetIndices(WorkbookPart workbookPart, Book workbook)
    {
        var indices = new Dictionary<uint, int>();
        foreach (var sheet in workbookPart.Workbook?.Sheets?.Elements<Sheet>() ?? [])
            if (sheet.SheetId?.Value is { } id && sheet.Name?.Value is { } name && workbook.FindSheet(name) is { } found)
                indices.TryAdd(id, workbook.Sheets.ToList().IndexOf(found));
        return indices;
    }

    private XDocument? Load(OpenXmlPart part)
    {
        using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
        return XDocument.Load(stream);
    }
}
