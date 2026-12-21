using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public interface IPivotPageTarget
{
    string? FilterPage(string pivotId, PivotField field, IReadOnlyCollection<string> excluded);
}

public sealed record PivotPageCell(PivotDefinition Pivot, PivotField Field, CellAddress Address);

public interface IPivotPageChoices
{
    IReadOnlyList<PivotPageCell> Cells(Workbook workbook, Worksheet sheet);

    IReadOnlyList<string> Labels(Workbook workbook, PivotPageCell cell);

    void Choose(Workbook workbook, PivotPageCell cell, string label);
}

public sealed class PivotPageChoices(
    IPivotEngine engine, IPivotSources sources, ITextCatalog texts, IPivotPageTarget target, IStatusBarService status, IPivotFormulas? formulas = null) : IPivotPageChoices
{
    public IReadOnlyList<PivotPageCell> Cells(Workbook workbook, Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        if (workbook.Pivots.Count == 0) return [];
        return
        [
            .. workbook.Pivots
                .Where(pivot => string.Equals(pivot.DestinationSheet, sheet.Name, StringComparison.OrdinalIgnoreCase))
                .SelectMany(pivot => pivot.In(PivotArea.Filter).Select((field, index) =>
                    new PivotPageCell(pivot, field, new CellAddress(pivot.Destination.Row + index, pivot.Destination.Column + 1)))),
        ];
    }

    public IReadOnlyList<string> Labels(Workbook workbook, PivotPageCell cell) => [texts["pivot.page.all"], .. Items(workbook, cell).Select(item => item.Label)];

    public void Choose(Workbook workbook, PivotPageCell cell, string label)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var items = Items(workbook, cell);
        var chosen = items.Where(item => item.Label == label).Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        var problem = target.FilterPage(cell.Pivot.Id, cell.Field, chosen.Count == 0 ? [] : [.. items.Select(item => item.Key).Where(key => !chosen.Contains(key))]);
        if (problem is not null) status.Report(problem, NotificationSeverity.Error);
    }

    private IReadOnlyList<(string Key, string Label)> Items(Workbook workbook, PivotPageCell cell)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(cell);
        if (sources.Open(workbook, cell.Pivot) is not { } source) return [];
        var previewer = new SourcePivotPreviewer(engine, source, new LedgerPivotLabels(texts).Create(), formulas);
        return [.. previewer.Items(cell.Field).Select(key => (key, key.Length == 0 ? texts["pivot.blank"] : previewer.ItemLabel(cell.Field, key)))];
    }
}
