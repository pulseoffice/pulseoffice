using Avalonia;
using Avalonia.Media;

namespace PulseOffice.Presentations.UI;

public sealed record DrawnMotionPath(AnimationEffect Effect, IReadOnlyList<Point> Points, Point Centre, Size Slide);

public sealed record MotionPathGrip(DrawnMotionPath Path, int Index)
{
    public bool IsEnd => Index == Path.Points.Count - 1;
}

public interface IMotionPathOverlay
{
    IReadOnlyList<DrawnMotionPath> Paths(Slide slide, SlideElement element, Rect bounds, Rect target);

    void Draw(DrawingContext context, IReadOnlyList<DrawnMotionPath> paths, IPen line, IBrush start, IBrush end);

    MotionPathGrip? GripAt(IReadOnlyList<DrawnMotionPath> paths, Point point);

    DrawnMotionPath Dragged(MotionPathGrip grip, Point point);

    string PathOf(DrawnMotionPath path);
}

public sealed class MotionPathOverlay(IMotionPaths paths) : IMotionPathOverlay
{
    private const double MarkerRadius = 5;
    private const double VertexSize = 6;
    private const int MostEditableVertices = 32;

    public IReadOnlyList<DrawnMotionPath> Paths(Slide slide, SlideElement element, Rect bounds, Rect target)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(element);
        var centre = bounds.Center;
        return [.. slide.Animations
            .Where(effect => effect.Category == AnimationCategory.MotionPath && effect.TargetId == element.Id)
            .Select(effect => new DrawnMotionPath(effect, [.. paths.Points(effect).Select(point => ToScreen(point, centre, target.Size))], centre, target.Size))];
    }

    public void Draw(DrawingContext context, IReadOnlyList<DrawnMotionPath> drawn, IPen line, IBrush start, IBrush end)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var path in drawn.Where(path => path.Points.Count > 1))
        {
            for (var index = 1; index < path.Points.Count; index++) context.DrawLine(line, path.Points[index - 1], path.Points[index]);
            if (Editable(path))
                for (var index = 1; index < path.Points.Count - 1; index++)
                    context.DrawRectangle(start, null, new Rect(path.Points[index].X - VertexSize / 2, path.Points[index].Y - VertexSize / 2, VertexSize, VertexSize));
            context.DrawEllipse(start, null, path.Points[0], MarkerRadius, MarkerRadius);
            context.DrawEllipse(end, null, path.Points[^1], MarkerRadius, MarkerRadius);
        }
    }

    public MotionPathGrip? GripAt(IReadOnlyList<DrawnMotionPath> drawn, Point point)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        if (drawn.LastOrDefault(path => path.Points.Count > 1 && Distance(path.Points[^1], point) <= MarkerRadius + 3) is { } ending)
            return new MotionPathGrip(ending, ending.Points.Count - 1);
        foreach (var path in drawn.Reverse().Where(Editable))
            for (var index = path.Points.Count - 2; index >= 1; index--)
                if (Distance(path.Points[index], point) <= VertexSize / 2 + 3) return new MotionPathGrip(path, index);
        return null;
    }

    public DrawnMotionPath Dragged(MotionPathGrip grip, Point point)
    {
        ArgumentNullException.ThrowIfNull(grip);
        var path = grip.Path;
        if (!grip.IsEnd)
            return path with { Points = [.. path.Points.Select((existing, index) => index == grip.Index ? point : existing)] };
        var relative = paths.EndingAt([.. path.Points.Select(existing => ToPath(existing, path))], ToPath(point, path));
        return path with { Points = [.. relative.Select(motion => ToScreen(motion, path.Centre, path.Slide))] };
    }

    public string PathOf(DrawnMotionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return paths.Polyline([.. path.Points.Select(point => ToPath(point, path))]);
    }

    private bool Editable(DrawnMotionPath path) => path.Points.Count > 2 && path.Points.Count <= MostEditableVertices;

    private Point ToScreen(MotionPoint point, Point centre, Size slide) => new(centre.X + point.X * slide.Width, centre.Y + point.Y * slide.Height);

    private MotionPoint ToPath(Point point, DrawnMotionPath path) => new(
        path.Slide.Width > 0 ? (point.X - path.Centre.X) / path.Slide.Width : 0,
        path.Slide.Height > 0 ? (point.Y - path.Centre.Y) / path.Slide.Height : 0);

    private static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
