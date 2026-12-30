using Avalonia;
using PulseOffice.Document.Slicers;

namespace PulseOffice.UI.Controls.Slicers;

public enum SlicerPart { None, Body, Item, MultiSelect, Clear, Level, Period, ScrollBack, ScrollForward }

public readonly record struct SlicerHit(SlicerPart Part, int Index = -1);

public sealed record SlicerButton(int Index, Rect Bounds);

public sealed record SlicerPlan(
    Rect Header, Rect MultiSelect, Rect Clear, IReadOnlyList<SlicerItem> Items, IReadOnlyList<SlicerButton> Buttons,
    Rect Track, Rect Thumb, int FirstLine, int LineCount, int VisibleLines)
{
    public int LastFirstLine => Math.Max(0, LineCount - VisibleLines);

    public SlicerPlan Mirrored(double width) => this with
    {
        MultiSelect = MirroredRect.Of(MultiSelect, width), Clear = MirroredRect.Of(Clear, width), Track = MirroredRect.Of(Track, width), Thumb = MirroredRect.Of(Thumb, width),
        Buttons = [.. Buttons.Select(button => button with { Bounds = MirroredRect.Of(button.Bounds, width) })],
    };
}

public sealed record TimelineCell(int Index, TimelinePeriod Period, Rect Bounds);

public sealed record TimelinePlan(
    Rect Header, Rect Clear, Rect Selection, Rect Level, Rect Headings, IReadOnlyList<TimelineCell> Cells,
    Rect Track, Rect Thumb, int FirstIndex, int Count, int VisibleCount)
{
    public int LastFirstIndex => Math.Max(0, Count - VisibleCount);

    public TimelinePlan Mirrored(double width) => this with
    {
        Clear = MirroredRect.Of(Clear, width), Selection = MirroredRect.Of(Selection, width), Level = MirroredRect.Of(Level, width),
        Track = MirroredRect.Of(Track, width), Thumb = MirroredRect.Of(Thumb, width),
        Cells = [.. Cells.Select(cell => cell with { Bounds = MirroredRect.Of(cell.Bounds, width) })],
    };
}

internal static class MirroredRect
{
    public static Rect Of(Rect rect, double width) => rect == default ? rect : rect.WithX(width - rect.Right);
}

public interface ISlicerLayout
{
    SlicerPlan Plan(SlicerObject slicer, Size size);

    TimelinePlan Plan(TimelineObject timeline, Size size);

    SlicerHit Hit(DataFilterObject content, Size size, Point point);
}

public sealed class SlicerLayout : ISlicerLayout
{
    private const double Padding = 6;
    private const double HeaderHeight = 22;
    private const double IconSize = 18;
    private const double Gap = 2;
    private const double TrackThickness = 9;
    private const double MinimumThumb = 14;
    private const double PeriodWidth = 32;
    private const double LineHeight = 16;
    private const double LevelWidth = 78;

    private readonly TimelinePeriods _periods = new();

    public SlicerPlan Plan(SlicerObject slicer, Size size)
    {
        ArgumentNullException.ThrowIfNull(slicer);
        var header = slicer.ShowCaption ? new Rect(0, 0, size.Width, Math.Min(HeaderHeight, size.Height)) : default;
        var clear = slicer.ShowCaption ? new Rect(size.Width - Padding - IconSize, 2, IconSize, IconSize) : default;
        var multiple = slicer.ShowCaption ? new Rect(clear.X - IconSize - Gap, 2, IconSize, IconSize) : default;
        var items = slicer.HideItemsWithoutData ? slicer.Items.Where(item => item.HasData).ToList() : slicer.Items;

        var top = header.Height + Padding;
        var area = new Rect(Padding, top, Math.Max(1, size.Width - (2 * Padding)), Math.Max(1, size.Height - top - Padding));
        var height = Math.Max(8, slicer.ButtonHeight.Value / 20.0);
        var columns = Math.Max(1, slicer.Columns);
        var lines = (items.Count + columns - 1) / columns;
        var visible = Math.Max(1, (int)Math.Floor((area.Height + Gap) / (height + Gap)));
        var scrolls = lines > visible;
        var width = Math.Max(1, (area.Width - (scrolls ? TrackThickness + Gap : 0) - ((columns - 1) * Gap)) / columns);
        var first = Math.Clamp(slicer.FirstLine, 0, Math.Max(0, lines - visible));

        var buttons = new List<SlicerButton>();
        for (var index = first * columns; index < Math.Min(items.Count, (first + visible) * columns); index++)
        {
            var line = (index / columns) - first;
            buttons.Add(new SlicerButton(index, new Rect(area.X + (index % columns * (width + Gap)), area.Y + (line * (height + Gap)), width, height)));
        }

        var track = scrolls ? new Rect(area.Right - TrackThickness, area.Y, TrackThickness, area.Height) : default;
        var thumb = scrolls ? Thumb(track, vertical: true, first, lines, visible) : default;
        return new SlicerPlan(header, multiple, clear, items, buttons, track, thumb, first, lines, visible);
    }

    public TimelinePlan Plan(TimelineObject timeline, Size size)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var header = timeline.ShowCaption ? new Rect(0, 0, size.Width, Math.Min(HeaderHeight, size.Height)) : default;
        var clear = timeline.ShowCaption ? new Rect(size.Width - Padding - IconSize, 2, IconSize, IconSize) : default;
        var top = header.Height + 3;
        var labels = timeline.ShowSelection || timeline.ShowLevels;
        var level = timeline.ShowLevels ? new Rect(Math.Max(Padding, size.Width - Padding - LevelWidth), top, Math.Min(LevelWidth, size.Width - (2 * Padding)), LineHeight) : default;
        var selection = timeline.ShowSelection ? new Rect(Padding, top, Math.Max(1, (timeline.ShowLevels ? level.X : size.Width - Padding) - Padding - Gap), LineHeight) : default;
        if (labels) top += LineHeight + 3;

        var headings = new Rect(Padding, top, Math.Max(1, size.Width - (2 * Padding)), timeline.Level == TimelineLevel.Years ? 0 : LineHeight);
        var strip = new Rect(Padding, headings.Bottom + LineHeight, headings.Width, 1);
        var bottom = size.Height - Padding - (timeline.ShowScrollbar ? TrackThickness + Gap + 2 : 0);
        strip = strip.WithHeight(Math.Max(6, bottom - strip.Y));

        var count = _periods.Count(timeline.Level, timeline.First, timeline.Last);
        var visible = Math.Max(1, (int)Math.Floor(strip.Width / PeriodWidth));
        var width = count < visible ? PeriodWidth : strip.Width / visible;
        var wanted = timeline.Scroll ?? timeline.SelectedFirst ?? timeline.First;
        var first = Math.Clamp(_periods.IndexOf(timeline.Level, timeline.First, wanted), 0, Math.Max(0, count - visible));
        var cells = Enumerable.Range(first, Math.Min(visible, count - first))
            .Select(index => new TimelineCell(index, _periods.At(timeline.Level, timeline.First, index), new Rect(strip.X + ((index - first) * width), strip.Y, width, strip.Height)))
            .ToList();

        var track = timeline.ShowScrollbar ? new Rect(Padding, size.Height - Padding - TrackThickness, headings.Width, TrackThickness) : default;
        var thumb = timeline.ShowScrollbar ? Thumb(track, vertical: false, first, count, visible) : default;
        return new TimelinePlan(header, clear, selection, level, headings, cells, track, thumb, first, count, visible);
    }

    public SlicerHit Hit(DataFilterObject content, Size size, Point point) => content switch
    {
        SlicerObject slicer => Hit(Plan(slicer, size), point),
        TimelineObject timeline => Hit(Plan(timeline, size), point),
        _ => new SlicerHit(SlicerPart.None),
    };

    private SlicerHit Hit(SlicerPlan plan, Point point)
    {
        if (plan.Clear.Contains(point)) return new SlicerHit(SlicerPart.Clear);
        if (plan.MultiSelect.Contains(point)) return new SlicerHit(SlicerPart.MultiSelect);
        if (plan.Track.Contains(point)) return new SlicerHit(point.Y < plan.Thumb.Center.Y ? SlicerPart.ScrollBack : SlicerPart.ScrollForward);
        return plan.Buttons.FirstOrDefault(button => button.Bounds.Contains(point)) is { } hit
            ? new SlicerHit(SlicerPart.Item, hit.Index)
            : new SlicerHit(SlicerPart.Body);
    }

    private SlicerHit Hit(TimelinePlan plan, Point point)
    {
        if (plan.Clear.Contains(point)) return new SlicerHit(SlicerPart.Clear);
        if (plan.Level.Contains(point)) return new SlicerHit(SlicerPart.Level);
        if (plan.Track.Contains(point)) return new SlicerHit(point.X < plan.Thumb.Center.X ? SlicerPart.ScrollBack : SlicerPart.ScrollForward);
        return plan.Cells.FirstOrDefault(cell => new Rect(cell.Bounds.X, cell.Bounds.Y - LineHeight, cell.Bounds.Width, cell.Bounds.Height + LineHeight).Contains(point)) is { } hit
            ? new SlicerHit(SlicerPart.Period, hit.Index)
            : new SlicerHit(SlicerPart.Body);
    }

    private Rect Thumb(Rect track, bool vertical, int first, int count, int visible)
    {
        var length = vertical ? track.Height : track.Width;
        var size = Math.Clamp(length * Math.Min(1, (double)visible / Math.Max(1, count)), Math.Min(MinimumThumb, length), length);
        var offset = count <= visible ? 0 : (length - size) * first / (count - visible);
        return vertical ? new Rect(track.X, track.Y + offset, track.Width, size) : new Rect(track.X + offset, track.Y, size, track.Height);
    }
}
