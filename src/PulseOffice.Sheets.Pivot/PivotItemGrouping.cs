using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Pivot;

public enum PivotGroupingOutcome { NotInPivot, Grouped, Ungrouped, Refused }

public interface IPivotItemGrouping
{
    PivotGroupingOutcome Group(Workbook workbook, string sheet, CellRange selection, PivotLabels labels, string groupPrefix);

    PivotGroupingOutcome Ungroup(Workbook workbook, string sheet, CellRange selection, PivotLabels labels);
}

public sealed class PivotItemGrouping(IPivotEngine engine, IPivotCoordinator coordinator, IPivotSheetLayout? layout = null, IPivotSources? sources = null) : IPivotItemGrouping
{
    private readonly IPivotSheetLayout _layout = layout ?? new PivotSheetLayout();
    private readonly IPivotSources _sources = sources ?? new PivotSources();

    public PivotGroupingOutcome Group(Workbook workbook, string sheet, CellRange selection, PivotLabels labels, string groupPrefix)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (Selected(workbook, sheet, selection) is not var (pivot, field, keys)) return PivotGroupingOutcome.NotInPivot;
        var grouped = field.ManualGroups.Select(group => PivotValues.TextKeyOf(group.Name)).ToHashSet(StringComparer.Ordinal);
        if (keys.Count == 0 || keys.Any(grouped.Contains) || field.DateGrouping != DateGrouping.None || field.NumericGroupInterval is not null)
            return PivotGroupingOutcome.Refused;

        var index = 1;
        while (field.ManualGroups.Any(group => group.Name == groupPrefix + index)) index++;
        var updated = field with { ManualGroups = [.. field.ManualGroups, new PivotItemGroup(groupPrefix + index, keys)] };
        return Apply(workbook, pivot, field, updated, labels) ? PivotGroupingOutcome.Grouped : PivotGroupingOutcome.Refused;
    }

    public PivotGroupingOutcome Ungroup(Workbook workbook, string sheet, CellRange selection, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (Selected(workbook, sheet, selection) is not var (pivot, field, keys)) return PivotGroupingOutcome.NotInPivot;
        var kept = field.ManualGroups.Where(group => !keys.Contains(PivotValues.TextKeyOf(group.Name), StringComparer.Ordinal)).ToList();
        if (kept.Count == field.ManualGroups.Count) return PivotGroupingOutcome.Refused;
        return Apply(workbook, pivot, field, field with { ManualGroups = kept }, labels) ? PivotGroupingOutcome.Ungrouped : PivotGroupingOutcome.Refused;
    }

    private bool Apply(Workbook workbook, PivotDefinition pivot, PivotField field, PivotField updated, PivotLabels labels)
    {
        var fields = pivot.Fields.Select(candidate => ReferenceEquals(candidate, field) ? updated : candidate).ToList();
        return coordinator.Apply(workbook, pivot with { Fields = fields }, labels).Succeeded;
    }

    private (PivotDefinition Pivot, PivotField Field, List<string> Keys)? Selected(Workbook workbook, string sheet, CellRange selection)
    {
        var pivot = workbook.Pivots.FirstOrDefault(candidate =>
            string.Equals(candidate.DestinationSheet, sheet, StringComparison.OrdinalIgnoreCase)
            && candidate.OutputRange is { } output && output.Contains(selection.Start));
        if (pivot is null || _sources.Open(workbook, pivot) is not { } source) return null;

        var table = engine.Build(pivot, source);
        var geometry = _layout.Plan(table, pivot);
        var rowFields = pivot.In(PivotArea.Row).ToList();
        var nodes = geometry.Rows
            .Where(row => row.SheetRow >= selection.Start.Row && row.SheetRow <= selection.End.Row)
            .SelectMany(row => row.CarriedRows.Append(row.TableRow))
            .Select(index => table.Rows[index])
            .Where(node => node.Kind == PivotNodeKind.Item)
            .ToList();
        if (nodes.Count == 0 || rowFields.Count == 0) return null;

        var depth = nodes.Max(node => node.Depth);
        var keys = nodes.Where(node => node.Depth == depth).Select(node => node.Label).Distinct(StringComparer.Ordinal).ToList();
        return depth < rowFields.Count ? (pivot, rowFields[depth], keys) : null;
    }
}
