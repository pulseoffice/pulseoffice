using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Book = PulseOffice.Sheets.Workbook;
using ModelCell = PulseOffice.Sheets.Cell;
using OutlineGroup = PulseOffice.Sheets.OutlineGroup;
using Sheet = PulseOffice.Sheets.Worksheet;
using XlsxCell = DocumentFormat.OpenXml.Spreadsheet.Cell;
using XlsxCellValue = DocumentFormat.OpenXml.Spreadsheet.CellValue;
using CellValue = PulseOffice.Sheets.Values.CellValue;

namespace PulseOffice.Formats.OpenXml;

internal sealed class SharedStrings
{
    private readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);

    public SharedStringTable Table { get; } = new();

    public int Intern(string text)
    {
        if (_index.TryGetValue(text, out var existing)) return existing;

        var position = _index.Count;
        Table.AppendChild(new SharedStringItem(new DocumentFormat.OpenXml.Spreadsheet.Text(_escape.Encode(text)) { Space = SpaceProcessingModeValues.Preserve }));
        _index[text] = position;
        return position;
    }

    public IReadOnlyList<string> Read(WorkbookPart part) =>
        part.SharedStringTablePart?.SharedStringTable is { } table ? [.. table.Elements<SharedStringItem>().Select(_codec.TextOf)] : [];

    private readonly XlsxCellCodec _codec = new();
    private readonly OoxmlTextEscape _escape = new();
}

internal sealed class XlsxCellCodec
{
    private readonly TokenMap<CellError> _errors = new(CellError.Value, "#VALUE!",
        (CellError.Null, "#NULL!"), (CellError.DivideByZero, "#DIV/0!"), (CellError.Value, "#VALUE!"),
        (CellError.Reference, "#REF!"), (CellError.Name, "#NAME?"), (CellError.Number, "#NUM!"), (CellError.NotAvailable, "#N/A"),
        (CellError.Spill, "#SPILL!"), (CellError.Calc, "#CALC!"));

    private readonly HashSet<CellError> _withoutFormulaLiteral = [CellError.Spill, CellError.Calc];

    public CellValue ErrorValue(string? token) => CellValue.FromError(_errors.Value(token));

    public bool IsFormulaLiteral(CellError error) => !_withoutFormulaLiteral.Contains(error);

    public void WriteValue(XlsxCell cell, CellValue value, SharedStrings strings)
    {
        switch (value.Kind)
        {
            case ValueKind.Number:
                if (!double.IsFinite(value.AsNumber()))
                {
                    cell.DataType = CellValues.Error;
                    cell.CellValue = new XlsxCellValue(_errors.Token(CellError.Number));
                    break;
                }
                cell.DataType = CellValues.Number;
                cell.CellValue = new XlsxCellValue(value.AsNumber().ToString("R", CultureInfo.InvariantCulture));
                break;
            case ValueKind.Boolean:
                cell.DataType = CellValues.Boolean;
                cell.CellValue = new XlsxCellValue(value.AsBoolean() ? "1" : "0");
                break;
            case ValueKind.Text when cell.CellFormula is not null:
                cell.DataType = CellValues.String;
                cell.CellValue = new XlsxCellValue(_escape.Encode(value.AsText()));
                break;
            case ValueKind.Text:
                cell.DataType = CellValues.SharedString;
                cell.CellValue = new XlsxCellValue(strings.Intern(value.AsText()).ToString(CultureInfo.InvariantCulture));
                break;
            case ValueKind.Error:
                cell.DataType = CellValues.Error;
                cell.CellValue = new XlsxCellValue(value.ErrorText);
                break;
        }
    }

    public CellValue ReadValue(XlsxCell cell, IReadOnlyList<string> strings)
    {
        var type = cell.DataType?.Value ?? CellValues.Number;

        if (type == CellValues.InlineString)
            return cell.InlineString is { } inline ? CellValue.Text(TextOf(inline)) : CellValue.Empty;

        var text = cell.CellValue?.Text;
        if (string.IsNullOrEmpty(text)) return CellValue.Empty;

        if (type == CellValues.SharedString)
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) && index >= 0 && index < strings.Count
                ? CellValue.Text(strings[index])
                : CellValue.Empty;
        if (type == CellValues.String) return CellValue.Text(_escape.Decode(text));
        if (type == CellValues.Boolean) return CellValue.Boolean(text == "1");
        if (type == CellValues.Error) return CellValue.FromError(_errors.Value(text));

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return CellValue.Text(text);
        return double.IsFinite(number) ? CellValue.Number(number) : CellValue.FromError(CellError.Number);
    }

    public string TextOf(DocumentFormat.OpenXml.OpenXmlCompositeElement item) => _escape.Decode(
        item.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.Text>()?.Text
        ?? string.Concat(item.Elements<Run>().Select(run => run.Text?.Text ?? string.Empty)));

    private readonly OoxmlTextEscape _escape = new();
}

internal sealed class OutlineLevels
{
    public (byte Level, bool Hidden)? Of(IReadOnlyList<OutlineGroup> groups, int index)
    {
        var containing = groups.Where(group => group.Contains(index)).ToList();
        return containing.Count == 0 ? null : ((byte)Math.Min(containing.Max(group => group.Level), 7), containing.Any(group => group.IsCollapsed));
    }

    public byte? Deepest(IReadOnlyList<OutlineGroup> groups) =>
        groups.Count == 0 ? null : (byte)Math.Min(groups.Max(group => group.Level), 7);

    public IEnumerable<int> CollapsedSummaries(IReadOnlyList<OutlineGroup> groups, bool after) =>
        groups.Where(group => group.IsCollapsed).Select(group => after ? group.Last + 1 : group.First - 1).Where(index => index >= 0);

    public void Rebuild(Dictionary<int, byte> levels, List<OutlineGroup> groups, Func<int, bool> isHidden)
    {
        var mine = levels.Select(entry => (Index: entry.Key, Value: entry.Value)).OrderBy(entry => entry.Index).ToList();
        if (mine.Count == 0) return;

        var start = mine[0].Index;
        var level = mine[0].Value;
        for (var position = 1; position <= mine.Count; position++)
        {
            var ends = position == mine.Count || mine[position].Value != level || mine[position].Index != mine[position - 1].Index + 1;
            if (!ends) continue;

            var last = mine[position - 1].Index;
            groups.Add(new OutlineGroup { First = start, Last = last, Level = level, IsCollapsed = Enumerable.Range(start, last - start + 1).All(isHidden) });
            if (position == mine.Count) break;

            start = mine[position].Index;
            level = mine[position].Value;
        }
    }
}

internal sealed class XlsxWriteContext(Book workbook, XlsxStyleMapper styles, XlsxConditionalMapper conditionals, SharedStrings strings)
{
    public XlsxUnreadableFormulas UnreadableFormulas { get; } = new();

    public ICommentIdentities CommentIdentities { get; } = new CommentIdentities(workbook);

    public Book Workbook => workbook;
    public XlsxStyleMapper Styles => styles;
    public XlsxConditionalMapper Conditionals => conditionals;
    public SharedStrings Strings => strings;
    public XlsxCellCodec Cells { get; } = new();
    public XlsxTableReferenceRules TableRules { get; } = new(workbook);
    public XlsxValidationListSheet ValidationLists { get; } = new();
    public OutlineLevels Outlines { get; } = new();
    public XlsxColumnMetrics Columns { get; } = new XlsxColumnMetricsFactory().For(new XlsxDefaultFont().Of(workbook));
    public bool UsesDynamicArrays { get; set; }
    public XlsxTablePlan Tables => _tables ??= new XlsxTablePlanner().Plan(workbook);
    private XlsxTablePlan? _tables;
    private readonly PulseOffice.Sheets.Engine.Operations.TableReferenceFlattening _tableReferences = new();

    public string Formula(string formula, int sheetIndex, CellAddress address) =>
        ExternalLinks.Indexed(_tableReferences.Flatten(formula, workbook, new SheetCell(sheetIndex, address), Tables.Writes), ExternalPlan);

    public XlsxExternalLinks ExternalLinks { get; } = new(new PulseOffice.Sheets.Engine.Operations.ExternalBookLinks());

    public XlsxExternalPlan ExternalPlan => _externalPlan ??= ExternalLinks.Plan(workbook);
    private XlsxExternalPlan? _externalPlan;
    private readonly XlsxDateEpochs _epochs = new();
    private readonly XlsxCalendarCells _calendar = new(workbook);

    public CellValue ExcelValue(CellValue value, bool formula, int numberFormatId) =>
        !formula && value.Kind == ValueKind.Number && _calendar.HasCalendarFormat(numberFormatId)
            ? CellValue.Number(_epochs.ToExcel(value.AsNumber(), workbook.Calculation.DateEpoch))
            : value;
}
