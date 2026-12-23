using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record FlashFillPlan(CellRange Range, IReadOnlyDictionary<CellAddress, CellValue> Values, int? StyleId = null);

public interface IFlashFill
{
    FlashFillPlan? Plan(Worksheet sheet, CellAddress target);
}

public sealed class FlashFill(
    ISheetRegions regions,
    IFlashFillInference inference,
    PulseOffice.Sheets.Formatting.ICellPresenter presenter,
    IFlashFillValues numbers,
    IFilterColumnDates dates) : IFlashFill
{
    private const double UnboundedWidth = 1000;

    public FlashFillPlan? Plan(Worksheet sheet, CellAddress target)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var region = regions.CurrentRegion(sheet, target);
        var columns = Enumerable.Range(region.Start.Column, region.ColumnCount).Where(column => column != target.Column).ToList();
        if (columns.Count == 0 || region.RowCount < 2) return null;

        for (var first = region.Start.Row; first <= region.Start.Row + 1; first++)
        {
            var rows = Enumerable.Range(first, region.End.Row - first + 1).ToList();
            var examples = rows.Select(row => new CellAddress(row, target.Column)).Where(address => !sheet.GetValue(address).IsEmpty).ToList();
            if (examples.Count == 0) continue;
            var outputs = examples.All(address => sheet.GetValue(address).Kind is ValueKind.Text)
                ? Texts(sheet, rows, columns, target.Column)
                : examples.All(address => sheet.GetValue(address).Kind is ValueKind.Number)
                    ? Numbers(sheet, rows, columns, target.Column, examples)
                    : null;
            if (outputs is null) continue;

            var values = new Dictionary<CellAddress, CellValue>();
            for (var index = 0; index < rows.Count; index++)
                if (outputs[index] is { IsEmpty: false } output && columns.Any(column => !sheet.GetValue(new CellAddress(rows[index], column)).IsEmpty))
                    values[new CellAddress(rows[index], target.Column)] = output;
            if (values.Count == 0) return null;
            var style = outputs.Any(output => output is { Kind: ValueKind.Number }) ? sheet.StyleIdAt(examples[0]) : (int?)null;
            return new FlashFillPlan(new CellRange(new CellAddress(first, target.Column), new CellAddress(region.End.Row, target.Column)), values, style);
        }
        return null;
    }

    private IReadOnlyList<CellValue?>? Texts(Worksheet sheet, List<int> rows, List<int> columns, int target)
    {
        var lines = rows.Select(row => new FlashFillRow(
            [.. columns.Select(column => Shown(sheet, new CellAddress(row, column)))],
            Shown(sheet, new CellAddress(row, target)) is { Length: > 0 } example ? example : null)).ToList();
        return inference.Infer(lines) is { } outputs
            ? [.. outputs.Select(output => output is { Length: > 0 } text ? CellValue.Text(text) : (CellValue?)null)]
            : null;
    }

    private IReadOnlyList<CellValue?>? Numbers(Worksheet sheet, List<int> rows, List<int> columns, int target, List<CellAddress> examples)
    {
        if (sheet.Owner is not { } workbook) return null;
        var exampleIsDate = examples.All(address => IsDate(workbook, sheet, address));
        if (!exampleIsDate && examples.Any(address => IsDate(workbook, sheet, address))) return null;
        var lines = rows.Select(row => new FlashFillValueRow(
            [.. columns.Select(column => Number(workbook, sheet, new CellAddress(row, column)))],
            sheet.GetValue(new CellAddress(row, target)) is { Kind: ValueKind.Number } example ? example.AsNumber() : null)).ToList();
        return numbers.Infer(lines, exampleIsDate) is { } outputs
            ? [.. outputs.Select(output => output is { } number ? CellValue.Number(number) : (CellValue?)null)]
            : null;
    }

    private bool IsDate(Workbook workbook, Worksheet sheet, CellAddress address) =>
        dates.TryRead(sheet, address, workbook.Styles, workbook.NumberFormats, out _);

    private FlashFillNumber? Number(Workbook workbook, Worksheet sheet, CellAddress address)
    {
        if (sheet.GetValue(address) is not { Kind: ValueKind.Number } value) return null;
        return new FlashFillNumber(value.AsNumber(), dates.TryRead(sheet, address, workbook.Styles, workbook.NumberFormats, out var moment) ? moment : null);
    }

    private string Shown(Worksheet sheet, CellAddress address)
    {
        if (!sheet.TryGetCell(address, out var cell) || cell.Value.Kind is ValueKind.Empty) return string.Empty;
        if (cell.Value.Kind is ValueKind.Text) return cell.Value.AsText();
        return sheet.Owner is { } workbook ? presenter.Present(cell, workbook.Styles, workbook.NumberFormats, UnboundedWidth).Text : string.Empty;
    }
}
