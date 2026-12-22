using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Pivot;

public sealed class ColumnFittingPivotCoordinator(IPivotCoordinator inner, IColumnAutoWidth widths) : IPivotCoordinator
{
    private const double BreathingPoints = 4;

    public OperationResult<CellRange> Apply(Workbook workbook, PivotDefinition definition, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(definition);
        var result = inner.Apply(workbook, definition, labels);
        if (result.Succeeded && workbook.FindSheet(definition.DestinationSheet) is { } sheet) Widen(workbook, sheet, result.Value);
        return result;
    }

    public OperationResult<int> RefreshAll(Workbook workbook, PivotLabels labels) => inner.RefreshAll(workbook, labels);

    public void Remove(Workbook workbook, string id) => inner.Remove(workbook, id);

    public int FollowCharts(Workbook workbook) => inner.FollowCharts(workbook);

    public PulseOffice.Charts.ChartDefinition LinkChart(Workbook workbook, PivotDefinition definition, PulseOffice.Charts.ChartDefinition chart) =>
        inner.LinkChart(workbook, definition, chart);

    private void Widen(Workbook workbook, Worksheet sheet, CellRange written)
    {
        for (var column = written.Start.Column; column <= written.End.Column; column++)
        {
            if (sheet.Layout.IsColumnHidden(column)) continue;
            if (widths.Measure(workbook, sheet, column, written, BreathingPoints) is { } needed && needed.Value > sheet.Layout.ColumnWidth(column).Value)
                sheet.Layout.SetColumnWidth(column, needed);
        }
    }
}
