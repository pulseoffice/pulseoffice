using PulseOffice.Document.Slicers;

namespace PulseOffice.Sheets.Pivot.Slicers;

public interface ISlicerFollower
{
    int Follow(Workbook workbook, PivotLabels labels);

    DataFilterObject Refreshed(Workbook workbook, DataFilterObject content, PivotLabels labels);
}

public sealed class SlicerFollower(ISlicerItems items) : ISlicerFollower
{
    public int Follow(Workbook workbook, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var changed = 0;
        foreach (var sheet in workbook.Sheets)
            for (var index = 0; index < sheet.Objects.Count; index++)
            {
                if (sheet.Objects[index].Content is not DataFilterObject content) continue;
                var refreshed = Refreshed(workbook, content, labels);
                if (refreshed.Equals(content)) continue;
                sheet.Objects[index] = sheet.Objects[index] with { Content = refreshed };
                changed++;
            }
        return changed;
    }

    public DataFilterObject Refreshed(Workbook workbook, DataFilterObject content, PivotLabels labels)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(content);
        return content switch
        {
            SlicerObject slicer when items.Of(workbook, slicer, labels) is { } current => slicer with { Items = current },
            TimelineObject timeline when items.DatesOf(workbook, timeline.Target) is var (first, last) => Selected(workbook, timeline with { First = first, Last = last }),
            _ => content,
        };
    }

    private TimelineObject Selected(Workbook workbook, TimelineObject timeline)
    {
        var range = workbook.Pivots.Where(pivot => timeline.Target.PivotIds.Contains(pivot.Id))
            .SelectMany(pivot => pivot.DateRanges)
            .FirstOrDefault(range => string.Equals(range.SourceName, timeline.Target.FieldName, StringComparison.Ordinal));
        return timeline with { SelectedFirst = range?.First, SelectedLast = range?.Last };
    }
}
