namespace PulseOffice.Drawing.Shapes;

public readonly record struct StrokeFrame(double Left, double Top, double Width, double Height);

public interface IStrokeHit
{
    bool Near(ShapeOutline unitPath, StrokeFrame frame, double x, double y, double tolerance);
}

public sealed class StrokeHit : IStrokeHit
{
    private const int CurveSteps = 16;

    public bool Near(ShapeOutline unitPath, StrokeFrame frame, double x, double y, double tolerance)
    {
        ArgumentNullException.ThrowIfNull(unitPath);
        var limit = tolerance * tolerance;
        foreach (var figure in unitPath.Figures)
        {
            ShapePoint? current = null;
            ShapePoint? start = null;
            foreach (var segment in figure.Segments)
            {
                switch (segment)
                {
                    case MoveSegment move:
                        current = start = Place(move.To, frame);
                        break;
                    case LineSegment line when current is { } from:
                        var to = Place(line.To, frame);
                        if (Distance(from, to, x, y) <= limit) return true;
                        current = to;
                        break;
                    case CubicSegment cubic when current is { } origin:
                        var (first, second, end) = (Place(cubic.First, frame), Place(cubic.Second, frame), Place(cubic.To, frame));
                        var previous = origin;
                        for (var step = 1; step <= CurveSteps; step++)
                        {
                            var next = Bezier(origin, first, second, end, step / (double)CurveSteps);
                            if (Distance(previous, next, x, y) <= limit) return true;
                            previous = next;
                        }
                        current = end;
                        break;
                    case CloseSegment when current is { } last && start is { } opening:
                        if (Distance(last, opening, x, y) <= limit) return true;
                        current = opening;
                        break;
                    default:
                        current = segment is ArcSegment arc ? Place(arc.To, frame) : current;
                        break;
                }
            }
        }
        return false;
    }

    private ShapePoint Place(ShapePoint point, StrokeFrame frame) => new(frame.Left + point.X * frame.Width, frame.Top + point.Y * frame.Height);

    private ShapePoint Bezier(ShapePoint p0, ShapePoint p1, ShapePoint p2, ShapePoint p3, double t)
    {
        var u = 1 - t;
        return new ShapePoint(
            u * u * u * p0.X + 3 * u * u * t * p1.X + 3 * u * t * t * p2.X + t * t * t * p3.X,
            u * u * u * p0.Y + 3 * u * u * t * p1.Y + 3 * u * t * t * p2.Y + t * t * t * p3.Y);
    }

    private double Distance(ShapePoint from, ShapePoint to, double x, double y)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var length = dx * dx + dy * dy;
        var t = length <= 0 ? 0 : Math.Clamp(((x - from.X) * dx + (y - from.Y) * dy) / length, 0, 1);
        var px = from.X + t * dx - x;
        var py = from.Y + t * dy - y;
        return px * px + py * py;
    }
}
