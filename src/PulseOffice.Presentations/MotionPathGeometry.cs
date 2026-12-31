using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Presentations;

public enum MotionPathEnd
{
    Start,
    Finish,
}

public interface IMotionPathGeometry
{
    PathBounds Bounds(FreeformPath shape);

    bool IsStraight(FreeformPath shape);

    bool IsClosed(FreeformPath shape);

    ShapePoint End(FreeformPath shape, MotionPathEnd end);

    FreeformPath Moved(FreeformPath shape, double across, double down);

    FreeformPath Fitted(FreeformPath shape, PathBounds box);

    FreeformPath Turned(FreeformPath shape, double degrees, double aspect);

    FreeformPath Flipped(FreeformPath shape, bool horizontally);

    FreeformPath EndingAt(FreeformPath shape, MotionPathEnd end, ShapePoint place, double aspect);
}

public sealed class MotionPathGeometry(IPathNormalizer normalizer) : IMotionPathGeometry
{
    private const double Flat = 1e-6;

    public MotionPathGeometry() : this(new PathNormalizer())
    {
    }

    public PathBounds Bounds(FreeformPath shape) => normalizer.Measure(shape);

    public bool IsStraight(FreeformPath shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return shape.Figures is [{ Nodes: [{ IsCurved: false }, { IsCurved: false }] }];
    }

    public bool IsClosed(FreeformPath shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return shape.Figures is [{ Closed: true }];
    }

    public ShapePoint End(FreeformPath shape, MotionPathEnd end)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (end == MotionPathEnd.Start) return shape.Figures[0].Nodes[0].Point;
        var last = shape.Figures[^1];
        return last.Closed ? last.Nodes[0].Point : last.Nodes[^1].Point;
    }

    public FreeformPath Moved(FreeformPath shape, double across, double down)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return shape.Mapped(point => new ShapePoint(point.X + across, point.Y + down));
    }

    public FreeformPath Fitted(FreeformPath shape, PathBounds box)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var from = Bounds(shape);
        double Placed(double value, double low, double span, double toLow, double toSpan) =>
            span < Flat ? toLow + toSpan / 2 : toLow + (value - low) / span * toSpan;
        return shape.Mapped(point => new ShapePoint(
            Placed(point.X, from.X, from.Width, box.X, box.Width),
            Placed(point.Y, from.Y, from.Height, box.Y, box.Height)));
    }

    public FreeformPath Turned(FreeformPath shape, double degrees, double aspect)
    {
        var bounds = Bounds(shape);
        var radians = degrees * Math.PI / 180;
        return Rotated(shape, new ShapePoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), Math.Cos(radians), Math.Sin(radians), aspect);
    }

    public FreeformPath Flipped(FreeformPath shape, bool horizontally)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var bounds = Bounds(shape);
        return shape.Mapped(point => horizontally
            ? point with { X = 2 * bounds.X + bounds.Width - point.X }
            : point with { Y = 2 * bounds.Y + bounds.Height - point.Y });
    }

    public FreeformPath EndingAt(FreeformPath shape, MotionPathEnd end, ShapePoint place, double aspect)
    {
        var (moving, anchor) = (End(shape, end), End(shape, end == MotionPathEnd.Start ? MotionPathEnd.Finish : MotionPathEnd.Start));
        var (fromX, fromY) = ((moving.X - anchor.X) * aspect, moving.Y - anchor.Y);
        var (toX, toY) = ((place.X - anchor.X) * aspect, place.Y - anchor.Y);
        var squared = fromX * fromX + fromY * fromY;
        return squared < Flat * Flat
            ? Moved(shape, place.X - moving.X, place.Y - moving.Y)
            : Rotated(shape, anchor, (fromX * toX + fromY * toY) / squared, (fromX * toY - fromY * toX) / squared, aspect);
    }

    private FreeformPath Rotated(FreeformPath shape, ShapePoint centre, double cos, double sin, double aspect) =>
        shape.Mapped(point =>
        {
            var (x, y) = ((point.X - centre.X) * aspect, point.Y - centre.Y);
            return new ShapePoint(centre.X + (x * cos - y * sin) / aspect, centre.Y + x * sin + y * cos);
        });
}
