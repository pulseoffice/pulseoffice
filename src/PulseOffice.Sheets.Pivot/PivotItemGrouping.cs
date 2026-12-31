using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Pivot;

public enum PivotGroupingOutcome { NotInPivot, Grouped, Ungrouped, Refused, Changed }

public sealed record PivotItemSelection(PivotDefinition Pivot, PivotField Field, IReadOnlyList<string> Keys, bool HasInnerLevel);

public interface IPivotItemGrouping
{
    PivotItemSelection? SelectedItems(Workbook workbook, string sheet, IReadOnlyList<CellRange> areas);

    PivotGroupingOutcome Group(Workbook workbook, string sheet, IReadOnlyList<CellRange> areas, PivotLabels labels, string groupPrefix);

    PivotGroupingOutcome Ungroup(Workbook workbook, string sheet, IReadOnlyList<CellRange> areas, PivotLabels labels);

    PivotGroupingOutcome GroupDates(Workbook workbook, PivotItemSelection selected, IReadOnlyCollection<DateGrouping> levels, PivotLabels labels, Func<DateGrouping, string> nameOf);

    PivotGroupingOutcome ShowDetail(Workbook workbook, PivotItemSelection selected, bool shown, PivotLabels labels);
}

public sealed class PivotItemGrouping(IPivotEngine engine, IPivotCoordinator coordinator, IPivotSheetLayout? layout = null, IPivotSources? sources = null, IPivotLevels? levels = null) : IPivotItemGrouping
{
    private readonly IPivotSheetLayout _layout = layout ?? new PivotSheetLayout();
    private readonly IPivotSources _sources = sources ?? new PivotSources();
    private readonly IPivotLevels _levels = levels ?? new PivotLevels();

    public PivotGroupingOutcome Group(Workbook workbook, string sheet, IReadOnlyList<CellRange> areas, PivotLabels labels, string groupPrefix) =>
        SelectedItems(workbook, sheet, areas) is { } selected
            ? Apply(workbook, _levels.Group(selected.Pivot, selected.Field, selected.Keys, groupPrefix), labels, PivotGroupingOutcome.Grouped)
            : PivotGroupingOutcome.NotInPivot;

    public PivotGroupingOutcome Ungroup(Workbook workbook, string sheet, IReadOnlyList<CellRange> areas, PivotLabels labels) =>
        SelectedItems(workbook, sheet, areas) is { } selected
            ? Apply(workbook, _levels.Ungroup(selected.Pivot, selected.Field, selected.Keys), labels, PivotGroupingOutcome.Ungrouped)
            : PivotGroupingOutcome.NotInPivot;

    public PivotGroupingOutcome GroupDates(Workbook workbook, PivotItemSelection selected, IReadOnlyCollection<DateGrouping> levels, PivotLabels labels, Func<DateGrouping, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return Apply(workbook, _levels.GroupDates(selected.Pivot, selected.Field, levels, nameOf), labels, PivotGroupingOutcome.Grouped);
    }

    public PivotGroupingOutcome ShowDetail(Workbook workbook, PivotItemSelection selected, bool shown, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return selected.HasInnerLevel
            ? Apply(workbook, _levels.ShowDetail(selected.Pivot, selected.Field, selected.Keys, shown), labels, PivotGroupingOutcome.Changed)
            : PivotGroupingOutcome.Refused;
    }

    private PivotGroupingOutcome Apply(Workbook workbook, PivotDefinition? updated, PivotLabels labels, PivotGroupingOutcome done) =>
        updated is not null && coordinator.Apply(workbook, updated, labels).Succeeded ? done : PivotGroupingOutcome.Refused;

    public PivotItemSelection? SelectedItems(Workbook workbook, string sheet, IReadOnlyList<CellRange> areas)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(areas);
        var pivot = workbook.Pivots.FirstOrDefault(candidate =>
            string.Equals(candidate.DestinationSheet, sheet, StringComparison.OrdinalIgnoreCase)
            && candidate.OutputRange is { } output && areas.All(area => output.Contains(area.Start)));
        if (pivot is null || _sources.Open(workbook, pivot) is not { } source) return null;

        var table = engine.Build(pivot, source);
        var geometry = _layout.Plan(table, pivot);
        var chosen = areas.Select(area => OnRows(pivot, table, geometry, area) ?? OnColumns(pivot, table, geometry, area)).ToList();
        return chosen is [{ } first, ..] && chosen.All(items => items is not null && ReferenceEquals(items.Field, first.Field))
            ? first with { Keys = [.. chosen.SelectMany(items => items!.Keys).Distinct(StringComparer.Ordinal)] }
            : null;
    }

    private PivotItemSelection? OnRows(PivotDefinition pivot, PivotTable table, PivotSheetGeometry geometry, CellRange selection)
    {
        var fields = pivot.In(PivotArea.Row).ToList();
        var nodes = geometry.Rows
            .Where(row => row.SheetRow >= selection.Start.Row && row.SheetRow <= selection.End.Row)
            .SelectMany(row => row.CarriedRows.Append(row.TableRow))
            .Select(index => table.Rows[index])
            .Where(node => node is { Kind: PivotNodeKind.Item, Path.Count: > 0 })
            .ToList();
        if (nodes.Count == 0 || fields.Count == 0) return null;

        var depth = nodes.Max(node => node.Depth);
        if (pivot.Layout != PivotLayout.Compact && selection.Start.Column >= geometry.Body.Column && selection.Start.Column < geometry.FirstDataColumn)
        {
            depth = Math.Min(depth, selection.Start.Column - geometry.Body.Column);
            if (nodes.All(node => node.IsValueLevel(depth))) return null;
            depth = nodes[0].FieldLevelAt(depth);
        }
        else if (nodes.All(node => node.IsValue)) return null;
        else depth = nodes.Max(node => node.FieldLevel);
        var keys = nodes.Where(node => node.FieldLevel >= depth).Select(node => node.Path[depth]).Distinct(StringComparer.Ordinal).ToList();
        return depth < fields.Count && keys.Count > 0 ? new PivotItemSelection(pivot, fields[depth], keys, depth + 1 < fields.Count) : null;
    }

    private PivotItemSelection? OnColumns(PivotDefinition pivot, PivotTable table, PivotSheetGeometry geometry, CellRange selection)
    {
        var fields = pivot.In(PivotArea.Column).ToList();
        var level = selection.Start.Row - geometry.Body.Row;
        if (level < 0 || level >= geometry.HeaderRows) return null;
        if (table.Columns.Count > 0 && pivot.HasOwnValuesLevel && !pivot.ValuesOnRows)
        {
            if (table.Columns[0].Node.IsValueLevel(level)) return null;
            level = table.Columns[0].Node.FieldLevelAt(level);
        }
        if (level >= fields.Count) return null;
        var keys = table.Columns
            .Where((_, at) => geometry.FirstDataColumn + at >= selection.Start.Column && geometry.FirstDataColumn + at <= selection.End.Column)
            .Where(column => column.Node.Kind == PivotNodeKind.Item && column.Node.Path.Count > level)
            .Select(column => column.Node.Path[level])
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return keys.Count == 0 ? null : new PivotItemSelection(pivot, fields[level], keys, level + 1 < fields.Count);
    }
}
