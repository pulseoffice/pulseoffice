using Avalonia;
using Avalonia.Media;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Presentations.UI;

public sealed record DrawnMotionPath(AnimationEffect Effect, FreeformPath Shape, IReadOnlyList<Point> Points, Point Centre, Size Slide)
{
    public Rect Frame => new(Centre, Slide);
}

public sealed record MotionPathGrip(DrawnMotionPath Path, MotionPathEnd End);

public sealed record MotionPathInks(IPen Line, IPen Chosen, IBrush Start, IBrush Finish);

public interface IMotionPathOverlay
{
    IReadOnlyList<DrawnMotionPath> Paths(Slide slide, SlideElement element, Rect bounds, Rect target);

    void Draw(DrawingContext context, IReadOnlyList<DrawnMotionPath> paths, string? chosenId, MotionPathInks inks);

    MotionPathGrip? GripAt(IReadOnlyList<DrawnMotionPath> paths, Point point);

    DrawnMotionPath? LineAt(IReadOnlyList<DrawnMotionPath> paths, Point point);

    ObjectBox? Box(DrawnMotionPath path);

    DrawnMotionPath Dragged(MotionPathGrip grip, Point point);

    DrawnMotionPath Moved(DrawnMotionPath path, Vector by);

    DrawnMotionPath Fitted(DrawnMotionPath path, ObjectBox box);

    DrawnMotionPath Turned(DrawnMotionPath path, double degrees);

    string PathOf(DrawnMotionPath path);
}

public sealed class MotionPathOverlay(IMotionPaths paths, IMotionPathGeometry geometry) : IMotionPathOverlay
{
    private const double MarkerRadius = 5;
    private const double Reach = 3;
    private const double Margin = 10;

    public IReadOnlyList<DrawnMotionPath> Paths(Slide slide, SlideElement element, Rect bounds, Rect target)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(element);
        return [.. slide.Animations
            .Where(effect => effect.Category == AnimationCategory.MotionPath && effect.TargetId == element.Id)
            .Select(effect => Reshaped(new DrawnMotionPath(effect, FreeformPath.Empty, [], bounds.Center, target.Size), paths.Shape(effect)))];
    }

    public void Draw(DrawingContext context, IReadOnlyList<DrawnMotionPath> drawn, string? chosenId, MotionPathInks inks)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(drawn);
        ArgumentNullException.ThrowIfNull(inks);
        foreach (var path in drawn.Where(path => path.Points.Count > 1))
        {
            var line = path.Effect.Id == chosenId ? inks.Chosen : inks.Line;
            for (var index = 1; index < path.Points.Count; index++) context.DrawLine(line, path.Points[index - 1], path.Points[index]);
            if (!geometry.IsClosed(path.Shape)) context.DrawEllipse(inks.Finish, null, End(path, MotionPathEnd.Finish), MarkerRadius, MarkerRadius);
            context.DrawEllipse(inks.Start, null, End(path, MotionPathEnd.Start), MarkerRadius, MarkerRadius);
        }
    }

    public MotionPathGrip? GripAt(IReadOnlyList<DrawnMotionPath> drawn, Point point)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        foreach (var path in drawn.Reverse().Where(path => !geometry.IsClosed(path.Shape)))
            foreach (var end in new[] { MotionPathEnd.Finish, MotionPathEnd.Start })
                if (Point.Distance(End(path, end), point) <= MarkerRadius + Reach) return new MotionPathGrip(path, end);
        return null;
    }

    public DrawnMotionPath? LineAt(IReadOnlyList<DrawnMotionPath> drawn, Point point)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        return drawn.LastOrDefault(path => Enumerable.Range(1, Math.Max(0, path.Points.Count - 1))
            .Any(index => ToSegment(point, path.Points[index - 1], path.Points[index]) <= Reach + 1));
    }

    public ObjectBox? Box(DrawnMotionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (geometry.IsStraight(path.Shape)) return null;
        var bounds = geometry.Bounds(path.Shape);
        return new ObjectBox(path.Centre.X + bounds.X * path.Slide.Width - Margin, path.Centre.Y + bounds.Y * path.Slide.Height - Margin,
            bounds.Width * path.Slide.Width + 2 * Margin, bounds.Height * path.Slide.Height + 2 * Margin);
    }

    public DrawnMotionPath Dragged(MotionPathGrip grip, Point point)
    {
        ArgumentNullException.ThrowIfNull(grip);
        var path = grip.Path;
        return Reshaped(path, geometry.EndingAt(path.Shape, grip.End, new ShapePoint(Across(path, point.X - path.Centre.X), Down(path, point.Y - path.Centre.Y)), Aspect(path)));
    }

    public DrawnMotionPath Moved(DrawnMotionPath path, Vector by)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Reshaped(path, geometry.Moved(path.Shape, Across(path, by.X), Down(path, by.Y)));
    }

    public DrawnMotionPath Fitted(DrawnMotionPath path, ObjectBox box)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Reshaped(path, geometry.Fitted(path.Shape, new PathBounds(
            Across(path, box.X + Margin - path.Centre.X), Down(path, box.Y + Margin - path.Centre.Y),
            Across(path, Math.Max(1, box.Width - 2 * Margin)), Down(path, Math.Max(1, box.Height - 2 * Margin)))));
    }

    public DrawnMotionPath Turned(DrawnMotionPath path, double degrees)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Reshaped(path, geometry.Turned(path.Shape, degrees, Aspect(path)));
    }

    public string PathOf(DrawnMotionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return paths.Text(path.Shape);
    }

    private DrawnMotionPath Reshaped(DrawnMotionPath path, FreeformPath shape) => path with
    {
        Shape = shape,
        Points = [.. paths.Trace(shape).Select(point => OnScreen(path, point.X, point.Y))],
    };

    private Point End(DrawnMotionPath path, MotionPathEnd end) => OnScreen(path, geometry.End(path.Shape, end).X, geometry.End(path.Shape, end).Y);

    private Point OnScreen(DrawnMotionPath path, double x, double y) => new(path.Centre.X + x * path.Slide.Width, path.Centre.Y + y * path.Slide.Height);

    private double Across(DrawnMotionPath path, double pixels) => path.Slide.Width > 0 ? pixels / path.Slide.Width : 0;

    private double Down(DrawnMotionPath path, double pixels) => path.Slide.Height > 0 ? pixels / path.Slide.Height : 0;

    private double Aspect(DrawnMotionPath path) => path.Slide.Height > 0 && path.Slide.Width > 0 ? path.Slide.Width / path.Slide.Height : 1;

    private double ToSegment(Point point, Point from, Point to)
    {
        var along = to - from;
        var squared = along.X * along.X + along.Y * along.Y;
        var share = squared <= 0 ? 0 : Math.Clamp(((point.X - from.X) * along.X + (point.Y - from.Y) * along.Y) / squared, 0, 1);
        return Point.Distance(point, from + along * share);
    }
}
