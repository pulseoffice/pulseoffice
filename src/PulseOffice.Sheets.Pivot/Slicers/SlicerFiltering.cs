using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Sheets.Pivot.Slicers;

public interface ISlicerFiltering
{
    IReadOnlyList<Worksheet> Touched(Workbook workbook, DataFilterObject content);

    OperationResult<int> Select(Workbook workbook, SlicerObject slicer, IReadOnlyCollection<string>? selected, PivotLabels labels);

    OperationResult<int> Select(Workbook workbook, TimelineObject timeline, DateOnly? first, DateOnly? last, PivotLabels labels);

    OperationResult<int> Connect(Workbook workbook, DataFilterObject content, IReadOnlyList<string> pivotIds, PivotLabels labels);
}

public sealed class SlicerFiltering(IPivotCoordinator pivots, IPivotSources sources, IPivotKeyColumns keys, ISlicerFields fields, ISlicerTables tables, ISlicerFollower follower) : ISlicerFiltering
{
    public IReadOnlyList<Worksheet> Touched(Workbook workbook, DataFilterObject content)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(content);
        return [.. Connected(workbook, content).Select(pivot => workbook.FindSheet(pivot.DestinationSheet)).OfType<Worksheet>().Distinct()];
    }

    public OperationResult<int> Select(Workbook workbook, SlicerObject slicer, IReadOnlyCollection<string>? selected, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(slicer);
        if (slicer.Target.TableName is not null) return SelectInTable(workbook, slicer, selected, labels);
        return ApplyAll(workbook, Connected(workbook, slicer), pivot => Filtered(workbook, pivot, slicer.Target, selected), labels);
    }

    public OperationResult<int> Select(Workbook workbook, TimelineObject timeline, DateOnly? first, DateOnly? last, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(timeline);
        return ApplyAll(workbook, Connected(workbook, timeline), pivot => Dated(pivot, timeline.Target.FieldName, first, last), labels);
    }

    public OperationResult<int> Connect(Workbook workbook, DataFilterObject content, IReadOnlyList<string> pivotIds, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(pivotIds);
        var selected = content is SlicerObject { IsFiltering: true } slicer ? slicer.Items.Where(item => item.Selected).Select(item => item.Key).ToList() : null;
        var changed = workbook.Pivots.Where(pivot => pivotIds.Contains(pivot.Id) != content.Target.PivotIds.Contains(pivot.Id)).ToList();
        var result = ApplyAll(workbook, changed, pivot =>
        {
            var joined = pivotIds.Contains(pivot.Id);
            return content is TimelineObject timeline
                ? Dated(pivot, content.Target.FieldName, joined ? timeline.SelectedFirst : null, joined ? timeline.SelectedLast : null)
                : Filtered(workbook, pivot, content.Target, joined ? selected : null);
        }, labels);
        if (!result.Succeeded) return result;

        foreach (var sheet in workbook.Sheets)
            for (var index = 0; index < sheet.Objects.Count; index++)
                if (sheet.Objects[index].Content is DataFilterObject known && known.Id == content.Id)
                    sheet.Objects[index] = sheet.Objects[index] with { Content = known with { Target = known.Target with { PivotIds = pivotIds } } };
        follower.Follow(workbook, labels);
        return result;
    }

    private List<PivotDefinition> Connected(Workbook workbook, DataFilterObject content) =>
        [.. workbook.Pivots.Where(pivot => content.Target.PivotIds.Contains(pivot.Id))];

    private OperationResult<int> ApplyAll(Workbook workbook, IReadOnlyList<PivotDefinition> connected, Func<PivotDefinition, PivotDefinition> change, PivotLabels labels)
    {
        var applied = 0;
        foreach (var pivot in connected)
        {
            var updated = change(pivot);
            if (ReferenceEquals(updated, pivot)) continue;
            var result = pivots.Apply(workbook, updated, labels);
            if (!result.Succeeded) return OperationResult<int>.Fail([.. result.Diagnostics]);
            applied++;
        }
        follower.Follow(workbook, labels);
        return OperationResult<int>.Ok(applied);
    }

    private PivotDefinition Filtered(Workbook workbook, PivotDefinition pivot, SlicerTarget target, IReadOnlyCollection<string>? selected)
    {
        if (sources.Open(workbook, pivot) is not { } source || fields.Resolve(pivot, source, target) is not { } field) return pivot;
        if (selected is null) return field.ExcludedValues.Count == 0 ? pivot : fields.Exclude(pivot, field, []);
        var excluded = keys.Of(source, field).Distinct(StringComparer.Ordinal).Except(selected, StringComparer.Ordinal).ToList();
        return excluded.ToHashSet(StringComparer.Ordinal).SetEquals(field.ExcludedValues) ? pivot : fields.Exclude(pivot, field, excluded);
    }

    private PivotDefinition Dated(PivotDefinition pivot, string field, DateOnly? first, DateOnly? last)
    {
        var known = pivot.DateRanges.FirstOrDefault(range => string.Equals(range.SourceName, field, StringComparison.Ordinal));
        var wanted = first is { } from && last is { } to ? new PivotDateRange(field, from, to) : null;
        if (known == wanted) return pivot;
        var others = pivot.DateRanges.Where(range => range != known);
        return pivot with { DateRanges = wanted is null ? [.. others] : [.. others, wanted] };
    }

    private OperationResult<int> SelectInTable(Workbook workbook, SlicerObject slicer, IReadOnlyCollection<string>? selected, PivotLabels labels)
    {
        if (tables.Find(workbook, slicer.Target) is not { } table)
            return OperationResult<int>.Fail(Diagnostic.Error("PVT008", $"The table '{slicer.Target.TableName}' does not exist.", slicer.Target.TableName ?? string.Empty));
        var filter = selected is null
            ? new ColumnFilter(table.Column)
            : new ColumnFilter(table.Column)
            {
                AllowedValues = selected.Where(key => key.Length > 0).Select(PivotValues.NameOf).ToHashSet(StringComparer.CurrentCultureIgnoreCase),
                IncludeBlanks = selected.Contains(string.Empty),
            };
        tables.Filter(workbook, table, filter);
        follower.Follow(workbook, labels);
        return OperationResult<int>.Ok(1);
    }
}
