using Avalonia;
using Avalonia.Media;

namespace PulseOffice.Presentations.UI;

public sealed record DrawnMotionPath(AnimationEffect Effect, IReadOnlyList<Point> Points);

public interface IMotionPathOverlay
{
    IReadOnlyList<DrawnMotionPath> Paths(Slide slide, SlideElement element, Rect bounds, Rect target);

    void Draw(DrawingContext context, IReadOnlyList<DrawnMotionPath> paths, IPen line, IBrush start, IBrush end);

    DrawnMotionPath? EndAt(IReadOnlyList<DrawnMotionPath> paths, Point point);

    string Moved(DrawnMotionPath path, Point end, Rect target);
}

public sealed class MotionPathOverlay(IMotionPaths paths) : IMotionPathOverlay
{
    private const double MarkerRadius = 5;

    public IReadOnlyList<DrawnMotionPath> Paths(Slide slide, SlideElement element, Rect bounds, Rect target)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(element);
        var centre = bounds.Center;
        return [.. slide.Animations
            .Where(effect => effect.Category == AnimationCategory.MotionPath && effect.TargetId == element.Id)
            .Select(effect => new DrawnMotionPath(effect, [.. paths.Points(effect).Select(point => new Point(centre.X + point.X * target.Width, centre.Y + point.Y * target.Height))]))];
    }

    public void Draw(DrawingContext context, IReadOnlyList<DrawnMotionPath> drawn, IPen line, IBrush start, IBrush end)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var path in drawn.Where(path => path.Points.Count > 1))
        {
            for (var index = 1; index < path.Points.Count; index++) context.DrawLine(line, path.Points[index - 1], path.Points[index]);
            context.DrawEllipse(start, null, path.Points[0], MarkerRadius, MarkerRadius);
            context.DrawEllipse(end, null, path.Points[^1], MarkerRadius, MarkerRadius);
        }
    }

    public DrawnMotionPath? EndAt(IReadOnlyList<DrawnMotionPath> drawn, Point point) =>
        drawn.LastOrDefault(path => path.Points.Count > 1 && Distance(path.Points[^1], point) <= MarkerRadius + 3);

    public string Moved(DrawnMotionPath path, Point end, Rect target)
    {
        ArgumentNullException.ThrowIfNull(path);
        var start = path.Points[0];
        return paths.Line(new MotionPoint(
            target.Width > 0 ? (end.X - start.X) / target.Width : 0,
            target.Height > 0 ? (end.Y - start.Y) / target.Height : 0));
    }

    private static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
