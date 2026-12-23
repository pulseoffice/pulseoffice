using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record FlashFillPlan(CellRange Range, IReadOnlyDictionary<CellAddress, string> Values);

public interface IFlashFill
{
    FlashFillPlan? Plan(Worksheet sheet, CellAddress target);
}

public sealed class FlashFill(ISheetRegions regions, IFlashFillInference inference, PulseOffice.Sheets.Formatting.ICellPresenter presenter) : IFlashFill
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
            var lines = rows.Select(row => new FlashFillRow(
                [.. columns.Select(column => Shown(sheet, new CellAddress(row, column)))],
                Shown(sheet, new CellAddress(row, target.Column)) is { Length: > 0 } example ? example : null)).ToList();
            if (inference.Infer(lines) is not { } outputs) continue;
            var values = new Dictionary<CellAddress, string>();
            for (var index = 0; index < rows.Count; index++)
                if (outputs[index] is { Length: > 0 } output && lines[index].Sources.Any(source => source.Length > 0))
                    values[new CellAddress(rows[index], target.Column)] = output;
            if (values.Count == 0) return null;
            return new FlashFillPlan(new CellRange(new CellAddress(first, target.Column), new CellAddress(region.End.Row, target.Column)), values);
        }
        return null;
    }

    private string Shown(Worksheet sheet, CellAddress address)
    {
        if (!sheet.TryGetCell(address, out var cell) || cell.Value.Kind is ValueKind.Empty) return string.Empty;
        if (cell.Value.Kind is ValueKind.Text) return cell.Value.AsText();
        return sheet.Owner is { } workbook ? presenter.Present(cell, workbook.Styles, workbook.NumberFormats, UnboundedWidth).Text : string.Empty;
    }
}
