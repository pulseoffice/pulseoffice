using Avalonia.Media.Immutable;
using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Slicers;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Slicers;

public interface ISlicerRenderer
{
    ISlicerLayout Layout { get; }

    void Render(DrawingContext context, DataFilterObject content, Rect bounds, double pixelsPerPoint, SlicerInk ink, CultureInfo culture, SlicerPreview? preview = null, bool mirrored = false);
}

public sealed record SlicerInk(IBrush Text, IBrush Paper)
{
    public static readonly SlicerInk OnPaper = new(
        new ImmutableSolidColorBrush(Palette.Colors(dark: false)[Palette.Keys.TextPrimary]),
        new ImmutableSolidColorBrush(Palette.Colors(dark: false)[Palette.Keys.Surface]));
}

public sealed record SlicerPreview(int First, int Last);

public sealed class SlicerRenderer(ITextCatalog? texts = null, ISlicerStyles? styles = null, ISlicerLayout? layout = null) : ISlicerRenderer
{
    private const double TextSize = 10;
    private const double SmallTextSize = 8.5;
    private const double Corner = 2;

    private readonly ISlicerStyles _styles = styles ?? new SlicerStyles();
    private readonly TimelinePeriods _periods = new();

    private string Word(string key) => texts?[key] ?? string.Empty;

    private string Quarter(string key, CultureInfo culture, params object[] parts) =>
        texts is null ? string.Join(' ', parts) : string.Format(culture, texts[key], parts);

    public ISlicerLayout Layout { get; } = layout ?? new SlicerLayout();

    public void Render(DrawingContext context, DataFilterObject content, Rect bounds, double pixelsPerPoint, SlicerInk ink, CultureInfo culture, SlicerPreview? preview = null, bool mirrored = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(ink);
        ArgumentNullException.ThrowIfNull(culture);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        var scale = pixelsPerPoint > 0 ? pixelsPerPoint : 1;
        var size = new Size(bounds.Width / scale, bounds.Height / scale);
        var look = _styles.Of(content.StyleName, ink);
        using var clip = context.PushClip(bounds);
        using var transform = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(bounds.X, bounds.Y));
        context.DrawRectangle(look.Paper, new Pen(look.Border, 0.75), new Rect(size).Deflate(0.4), Corner, Corner);
        if (content is SlicerObject slicer) Paint(context, slicer, mirrored ? Layout.Plan(slicer, size).Mirrored(size.Width) : Layout.Plan(slicer, size), look, culture, preview, mirrored);
        else if (content is TimelineObject timeline) Paint(context, timeline, mirrored ? Layout.Plan(timeline, size).Mirrored(size.Width) : Layout.Plan(timeline, size), look, culture, preview, mirrored);
    }

    private void Paint(DrawingContext context, SlicerObject slicer, SlicerPlan plan, SlicerLook look, CultureInfo culture, SlicerPreview? preview, bool mirrored)
    {
        if (slicer.ShowCaption)
        {
            Header(context, slicer.Caption, plan.Header, mirrored ? plan.MultiSelect.Right : plan.MultiSelect.X, look, culture, mirrored);
            if (slicer.MultiSelect) context.DrawRectangle(look.Selected, null, plan.MultiSelect, Corner, Corner);
            Checks(context, plan.MultiSelect, slicer.MultiSelect ? look.SelectedText : look.HeaderText);
            Funnel(context, plan.Clear, slicer.IsFiltering, look);
        }

        foreach (var button in plan.Buttons)
        {
            var item = plan.Items[button.Index];
            var selected = preview is null ? item.Selected : button.Index >= preview.First && button.Index <= preview.Last;
            var dimmed = slicer.DimItemsWithoutData && !item.HasData;
            context.DrawRectangle(selected ? dimmed ? look.SelectedDimmed : look.Selected : look.Paper, new Pen(selected ? look.SelectedBorder : look.Border, 0.6), button.Bounds, Corner, Corner);
            var text = selected ? dimmed ? look.SelectedDimmedText : look.SelectedText : dimmed ? look.DimmedText : look.Text;
            Write(context, item.Label.Length > 0 ? item.Label : Word("pivot.blank"), button.Bounds.Deflate(new Thickness(5, 0)), TextSize, text, culture, Start(mirrored));
        }

        Scroll(context, plan.Track, plan.Thumb, look);
    }

    private void Paint(DrawingContext context, TimelineObject timeline, TimelinePlan plan, SlicerLook look, CultureInfo culture, SlicerPreview? preview, bool mirrored)
    {
        if (timeline.ShowCaption)
        {
            Header(context, timeline.Caption, plan.Header, mirrored ? plan.Clear.Right : plan.Clear.X, look, culture, mirrored);
            Funnel(context, plan.Clear, timeline.IsFiltering, look);
        }

        (DateOnly First, DateOnly Last) selected = preview is { } dragged
            ? (_periods.At(timeline.Level, timeline.First, dragged.First).First, _periods.At(timeline.Level, timeline.First, dragged.Last).Last)
            : timeline is { SelectedFirst: { } from, SelectedLast: { } to } ? (from, to) : (DateOnly.MinValue, DateOnly.MaxValue);
        if (timeline.ShowSelection)
            Write(context, Describe(timeline, preview is null && !timeline.IsFiltering ? null : selected, culture), plan.Selection, TextSize, look.Text, culture, Start(mirrored));
        if (timeline.ShowLevels)
        {
            Write(context, Word("slicer.level." + timeline.Level), plan.Level.Deflate(mirrored ? new Thickness(11, 0, 0, 0) : new Thickness(0, 0, 11, 0)), SmallTextSize, look.Text, culture, Start(!mirrored));
            var arrow = mirrored ? plan.Level.X + 5 : plan.Level.Right - 5;
            var middle = plan.Level.Center.Y;
            context.DrawLine(new Pen(look.Text, 1), new Point(arrow - 3, middle - 1.5), new Point(arrow, middle + 1.5));
            context.DrawLine(new Pen(look.Text, 1), new Point(arrow, middle + 1.5), new Point(arrow + 3, middle - 1.5));
        }

        string? heading = null;
        foreach (var cell in plan.Cells)
        {
            var bar = cell.Bounds.Deflate(new Thickness(0.75, 0));
            var chosen = cell.Period.Last >= selected.First && cell.Period.First <= selected.Last;
            context.DrawRectangle(chosen ? look.Selected : look.Track, null, bar, Corner, Corner);
            Write(context, LabelOf(timeline.Level, cell.Period, culture), new Rect(cell.Bounds.X, cell.Bounds.Y - 15, cell.Bounds.Width, 14), SmallTextSize, look.Text, culture, TextAlignment.Center);
            if (HeadingOf(timeline.Level, cell.Period, culture) is not { } title || title == heading) continue;
            heading = title;
            var last = plan.Cells.Last(other => HeadingOf(timeline.Level, other.Period, culture) == title);
            var whole = cell.Bounds.Union(last.Bounds);
            Write(context, title, new Rect(whole.X + (mirrored ? 0 : 1), plan.Headings.Y, whole.Width - 1, plan.Headings.Height), SmallTextSize, look.HeaderText, culture, Start(mirrored));
        }

        Scroll(context, plan.Track, plan.Thumb, look);
    }

    private string Describe(TimelineObject timeline, (DateOnly First, DateOnly Last)? selected, CultureInfo culture)
    {
        if (selected is not { } period) return Word("slicer.timeline.all");
        var first = _periods.Of(timeline.Level, period.First);
        var last = _periods.Of(timeline.Level, period.Last);
        var start = Full(timeline.Level, first, culture);
        return first == last ? start : start + " \u2013 " + Full(timeline.Level, last, culture);
    }

    private string Full(TimelineLevel level, TimelinePeriod period, CultureInfo culture) => level switch
    {
        TimelineLevel.Years => period.First.Year.ToString(culture),
        TimelineLevel.Quarters => Quarter("pivot.quarter", culture, period.First.Year, ((period.First.Month - 1) / 3) + 1),
        TimelineLevel.Months => period.First.ToString("MMM yyyy", culture),
        _ => period.First.ToString("d", culture),
    };

    private string LabelOf(TimelineLevel level, TimelinePeriod period, CultureInfo culture) => level switch
    {
        TimelineLevel.Years => period.First.Year.ToString(culture),
        TimelineLevel.Quarters => Quarter("pivot.quarterPart", culture, ((period.First.Month - 1) / 3) + 1),
        TimelineLevel.Months => culture.DateTimeFormat.GetAbbreviatedMonthName(period.First.Month),
        _ => period.First.Day.ToString(culture),
    };

    private string? HeadingOf(TimelineLevel level, TimelinePeriod period, CultureInfo culture) => level switch
    {
        TimelineLevel.Years => null,
        TimelineLevel.Days => period.First.ToString("MMM yyyy", culture),
        _ => period.First.Year.ToString(culture),
    };

    private static TextAlignment Start(bool mirrored) => mirrored ? TextAlignment.Right : TextAlignment.Left;

    private void Header(DrawingContext context, string caption, Rect header, double end, SlicerLook look, CultureInfo culture, bool mirrored)
    {
        context.FillRectangle(look.Header, header.Deflate(new Thickness(0.8, 0.8, 0.8, 0)));
        context.DrawLine(new Pen(look.SelectedBorder, 0.75), header.BottomLeft, header.BottomRight);
        Write(context, caption, (mirrored ? new Rect(end + 2, header.Y, Math.Max(1, header.Right - end - 8), header.Height) : new Rect(6, header.Y, Math.Max(1, end - 8), header.Height)), TextSize + 1, look.HeaderText, culture, Start(mirrored), FontWeight.SemiBold);
    }

    private void Checks(DrawingContext context, Rect bounds, IBrush brush)
    {
        var pen = new Pen(brush, 1.1);
        for (var line = 0; line < 2; line++)
        {
            var y = bounds.Y + 6 + (line * 6);
            context.DrawLine(pen, new Point(bounds.X + 4, y), new Point(bounds.X + 5.5, y + 1.5));
            context.DrawLine(pen, new Point(bounds.X + 5.5, y + 1.5), new Point(bounds.X + 8, y - 1.5));
            context.DrawLine(pen, new Point(bounds.X + 9.5, y), new Point(bounds.X + 14, y));
        }
    }

    private void Funnel(DrawingContext context, Rect bounds, bool active, SlicerLook look)
    {
        var pen = new Pen(active ? look.HeaderText : look.DimmedText, 1.1, lineJoin: PenLineJoin.Round);
        var funnel = new StreamGeometry();
        using (var path = funnel.Open())
        {
            path.BeginFigure(new Point(bounds.X + 3.5, bounds.Y + 4), isFilled: false);
            path.LineTo(new Point(bounds.X + 13.5, bounds.Y + 4));
            path.LineTo(new Point(bounds.X + 9.75, bounds.Y + 8.5));
            path.LineTo(new Point(bounds.X + 9.75, bounds.Y + 13.5));
            path.LineTo(new Point(bounds.X + 7.25, bounds.Y + 12));
            path.LineTo(new Point(bounds.X + 7.25, bounds.Y + 8.5));
            path.EndFigure(isClosed: true);
        }
        context.DrawGeometry(null, pen, funnel);
        if (!active) return;
        var cross = new Pen(look.Alert, 1.3);
        context.DrawLine(cross, new Point(bounds.X + 11, bounds.Y + 10), new Point(bounds.X + 15, bounds.Y + 14));
        context.DrawLine(cross, new Point(bounds.X + 15, bounds.Y + 10), new Point(bounds.X + 11, bounds.Y + 14));
    }

    private void Scroll(DrawingContext context, Rect track, Rect thumb, SlicerLook look)
    {
        if (track.Width <= 0 || track.Height <= 0) return;
        context.DrawRectangle(look.Track, null, track, Corner, Corner);
        context.DrawRectangle(look.Thumb, null, thumb.Deflate(1.5), Corner, Corner);
    }

    private void Write(DrawingContext context, string text, Rect bounds, double size, IBrush brush, CultureInfo culture, TextAlignment alignment, FontWeight weight = FontWeight.Normal)
    {
        if (bounds.Width <= 1 || text.Length == 0) return;
        var formatted = new FormattedText(text, culture, ReadingDirection.Of(text), new Typeface(FontFamily.Default, FontStyle.Normal, weight), size, brush)
        {
            MaxTextWidth = bounds.Width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment,
        };
        context.DrawText(formatted, new Point(bounds.X, bounds.Y + ((bounds.Height - formatted.Height) / 2)));
    }
}
