using System.Globalization;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Book = PulseOffice.Sheets.Workbook;
using CellValue = PulseOffice.Sheets.Values.CellValue;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxRevisionReader
{
    private readonly XNamespace _main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private readonly XNamespace _relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private readonly XlsxCellCodec _cells = new();

    private readonly XlsxFormulaSyntax _formulas = new();

    public int Read(WorkbookPart workbookPart, Book workbook)
    {
        if (workbookPart.WorkbookRevisionHeaderPart is not { } headerPart) return 0;
        var headers = Load(headerPart);
        if (headers?.Root is not { } root) return 0;

        var sheets = SheetIndices(workbookPart, workbook);
        var changes = new List<TrackedChange>();
        foreach (var header in root.Elements(_main + "header"))
        {
            if ((string?)header.Attribute(_relationships + "id") is not { Length: > 0 } id
                || !headerPart.TryGetPartById(id, out var logPart)
                || Load(logPart)?.Root is not { } log) continue;
            var author = (string?)header.Attribute("userName") is { Length: > 0 } name ? name : null;
            var at = DateTimeOffset.TryParse((string?)header.Attribute("dateTime"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var moment) ? moment : DateTimeOffset.Now;
            foreach (var change in log.Elements(_main + "rcc"))
                if (Change(change, sheets, workbook, author, at) is { } tracked) changes.Add(tracked);
        }

        var changeLog = workbook.Changes;
        changeLog.IsRecording = (string?)root.Attribute("trackRevisions") is not ("0" or "false");
        changeLog.Import(changes);
        return changes.Count;
    }

    private TrackedChange? Change(XElement change, IReadOnlyDictionary<uint, int> sheets, Book workbook, string? author, DateTimeOffset at)
    {
        if (!uint.TryParse((string?)change.Attribute("sId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sheetId)
            || !sheets.TryGetValue(sheetId, out var sheetIndex)) return null;
        var after = change.Element(_main + "nc");
        var before = change.Element(_main + "oc");
        if ((string?)(after ?? before)?.Attribute("r") is not { } reference || !CellAddress.TryParseA1(reference, out var address)) return null;

        var current = workbook.Sheets[sheetIndex][address];
        return new TrackedChange
        {
            Id = (string?)change.Attribute("rId") is { Length: > 0 } revision ? "xlsx-" + revision : Guid.NewGuid().ToString("N"),
            SheetIndex = sheetIndex,
            Address = address,
            Before = before is null ? CellValue.Empty : Value(before),
            After = after is null ? CellValue.Empty : Value(after),
            FormulaBefore = Formula(before),
            FormulaAfter = after is null ? null : Formula(after) ?? current.Formula,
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
            "inlineStr" => CellValue.Text(string.Concat(cell.Element(_main + "is")?.Descendants(_main + "t").Select(run => run.Value) ?? [])),
            "str" or "s" => text is null ? CellValue.Empty : CellValue.Text(text),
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
