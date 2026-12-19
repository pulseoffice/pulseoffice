using PulseOffice.Document.Embedding;

namespace PulseOffice.Drawing.Shapes;

public readonly record struct StrokeHolder(bool FlipHorizontal, bool FlipVertical, double RotationDegrees);

public interface IObjectStrokeHit
{
    bool Hits(EmbeddedObject content, StrokeFrame frame, double x, double y, StrokeHolder holder = default);
}

public sealed class ObjectStrokeHit(IStrokeHit strokes) : IObjectStrokeHit
{
    private const double Tolerance = 4;

    private readonly ShapeOutline _falling = new([new ShapeFigure([new MoveSegment(new ShapePoint(0, 0)), new LineSegment(new ShapePoint(1, 1))])]);

    private readonly ShapeOutline _rising = new([new ShapeFigure([new MoveSegment(new ShapePoint(0, 1)), new LineSegment(new ShapePoint(1, 0))])]);

    public bool Hits(EmbeddedObject content, StrokeFrame frame, double x, double y, StrokeHolder holder = default) =>
        Stroke(content, holder) is not { } path || strokes.Near(path, frame, x, y, Tolerance);

    private ShapeOutline? Stroke(EmbeddedObject content, StrokeHolder holder) => content switch
    {
        ConnectorObject { Path.Figures.Count: > 0 } connector when Upright(holder.RotationDegrees) => connector.Path,
        ShapeObject { Shape: ShapeKind.Line, Dimension: null } line when Upright(holder.RotationDegrees) && Upright(line.RotationDegrees) =>
            (line.FlipHorizontal != holder.FlipHorizontal) != (line.FlipVertical != holder.FlipVertical) ? _rising : _falling,
        _ => null,
    };

    private bool Upright(double degrees) => Math.Abs(degrees) < 1e-9;
}
