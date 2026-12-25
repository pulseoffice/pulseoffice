using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI.Rendering;

public sealed class SlideCommentMarkers
{
    public const double Side = 18;

    private const double Gap = 3;

    private readonly IBrush _fill = new ImmutableSolidColorBrush(Color.FromArgb(235, 250, 204, 21));
    private readonly IPen _edge = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(255, 161, 98, 7)), 1);
    private readonly IBrush _ink = new ImmutableSolidColorBrush(Color.FromArgb(255, 92, 60, 4));

    public IReadOnlyList<Rect> Place(IReadOnlyList<Point> anchors, IReadOnlyList<Rect> texts, Rect slide)
    {
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(texts);
        var placed = new List<Rect>(anchors.Count);
        foreach (var anchor in anchors)
        {
            var marker = Within(new Rect(anchor.X, anchor.Y, Side, Side), slide);
            if (texts.FirstOrDefault(text => text.Intersects(marker)) is { Width: > 0 } covered)
                marker = Within(new Rect(marker.X, covered.Y - Side - Gap, Side, Side), slide);
            while (placed.Any(other => other.Intersects(marker)) && marker.Right + Side + Gap <= slide.Right)
                marker = marker.Translate(new Vector(Side + Gap, 0));
            placed.Add(marker);
        }
        return placed;
    }

    public IReadOnlyList<(SlideComment Comment, Rect Marker)> Markers(Slide slide, Rect target, double scale, Func<SlideElement, Rect> bounds)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(bounds);
        var anchors = slide.Comments.Select(comment => new Point(target.X + comment.X.Value * scale, target.Y + comment.Y.Value * scale)).ToList();
        var texts = slide.Elements.OfType<TextElement>().Where(element => !element.Hidden && !element.Text.IsEmpty).Select(bounds).ToList();
        return [.. slide.Comments.Zip(Place(anchors, texts, target))];
    }

    public (SlideComment Comment, Rect Marker)? At(Slide slide, Rect target, double scale, Func<SlideElement, Rect> bounds, Point point) =>
        Markers(slide, target, scale, bounds).Reverse().Where(each => each.Marker.Contains(point)).Select(each => ((SlideComment, Rect)?)each).FirstOrDefault();

    public void Paint(DrawingContext context, Slide slide, Rect target, double scale, Func<SlideElement, Rect> bounds)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var (comment, marker) in Markers(slide, target, scale, bounds))
        {
            context.DrawRectangle(_fill, _edge, marker, 4, 4);
            var initial = string.IsNullOrEmpty(comment.Author) ? "?" : comment.Author[..1].ToUpperInvariant();
            var text = new FormattedText(initial, CultureInfo.CurrentCulture, ReadingDirection.Of(initial), new Typeface(FontFamily.Default, weight: FontWeight.Bold), 11, _ink);
            context.DrawText(text, new Point(marker.X + (Side - text.Width) / 2, marker.Y + (Side - text.Height) / 2));
        }
    }

    private Rect Within(Rect marker, Rect slide) => new(
        Math.Clamp(marker.X, slide.X, Math.Max(slide.X, slide.Right - Side)),
        Math.Clamp(marker.Y, slide.Y, Math.Max(slide.Y, slide.Bottom - Side)), Side, Side);
}
