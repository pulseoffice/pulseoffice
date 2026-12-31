using System.Globalization;
using System.Text;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Presentations;

public readonly record struct MotionPoint(double X, double Y);

public interface IMotionPaths
{
    IReadOnlyList<MotionPoint> Points(AnimationEffect effect);

    MotionPoint At(AnimationEffect effect, double progress);

    FreeformPath Shape(AnimationEffect effect);

    IReadOnlyList<MotionPoint> Trace(FreeformPath shape);

    string Text(FreeformPath shape);

    string Reversed(AnimationEffect effect);
}

public sealed class MotionPaths(IMotionPathShapes shapes, ISvgPathParser parser) : IMotionPaths
{
    public MotionPaths() : this(new MotionPathShapes(), new SvgPathParser())
    {
    }

    private const int CurveSamples = 24;
    private const int Decimals = 5;
    private const double SamePlace = 0.00002;
    private const double SameDirection = 0.02;
    private const string Fallback = "M 0 0 L 0 0.25 E";

    public IReadOnlyList<MotionPoint> Points(AnimationEffect effect) => Trace(Shape(effect));

    public FreeformPath Shape(AnimationEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return Read(effect.MotionPath) ?? Read(shapes.PathOf(effect.Preset)) ?? Read(Fallback)!;
    }

    public IReadOnlyList<MotionPoint> Trace(FreeformPath shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var points = new List<MotionPoint>();
        foreach (var figure in shape.Figures.Where(figure => figure.Nodes.Count > 0))
        {
            points.Add(new MotionPoint(figure.Nodes[0].Point.X, figure.Nodes[0].Point.Y));
            foreach (var (from, to) in Joins(figure)) points.AddRange(Join(from, to));
        }
        return points;
    }

    public MotionPoint At(AnimationEffect effect, double progress)
    {
        var points = Points(effect);
        var lengths = new double[points.Count];
        for (var index = 1; index < points.Count; index++)
            lengths[index] = lengths[index - 1] + Distance(points[index - 1], points[index]);
        var total = lengths[^1];
        if (total <= 0) return points[0];
        var wanted = Math.Clamp(progress, 0, 1) * total;
        var segment = 1;
        while (segment < points.Count - 1 && lengths[segment] < wanted) segment++;
        var span = lengths[segment] - lengths[segment - 1];
        var t = span <= 0 ? 0 : (wanted - lengths[segment - 1]) / span;
        var (start, end) = (points[segment - 1], points[segment]);
        return new MotionPoint(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t);
    }

    public string Text(FreeformPath shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var text = new StringBuilder();
        foreach (var figure in shape.Figures.Where(figure => figure.Nodes.Count > 0))
        {
            Append(text, "M", figure.Nodes[0].Point);
            foreach (var (from, to) in Joins(figure))
                if (from.After is null && to.Before is null) Append(text, "L", to.Point);
                else Append(text, "C", from.After ?? from.Point, to.Before ?? to.Point, to.Point);
            if (figure.Closed) text.Append("Z ");
        }
        return text.Append('E').ToString();
    }

    public string Reversed(AnimationEffect effect)
    {
        var shape = Shape(effect);
        return Text(shape with { Figures = [.. shape.Figures.Reverse().Select(Backwards)] });
    }

    private PathFigure Backwards(PathFigure figure)
    {
        IEnumerable<PathNode> nodes = figure.Closed ? [figure.Nodes[0], .. figure.Nodes.Skip(1).Reverse()] : figure.Nodes.Reverse();
        return figure with { Nodes = [.. nodes.Select(node => node with { Before = node.After, After = node.Before })] };
    }

    private FreeformPath? Read(string? data)
    {
        if (string.IsNullOrWhiteSpace(data)) return null;
        var read = FreeformPath.FromOutline(parser.Parse(data));
        var figures = read.Figures.Where(figure => figure.Nodes.Count > 1).Select(Tidied).ToList();
        return figures.Count == 0 ? null : new FreeformPath(figures);
    }

    private PathFigure Tidied(PathFigure figure)
    {
        var nodes = figure.Nodes.ToList();
        var closed = figure.Closed;
        if (nodes.Count > 2 && Meet(nodes[0].Point, nodes[^1].Point))
        {
            nodes[0] = nodes[0] with { Before = nodes[^1].Before };
            nodes.RemoveAt(nodes.Count - 1);
            closed = true;
        }
        return new PathFigure([.. nodes.Select(node => node with { Kind = KindOf(node) })]) { Closed = closed };
    }

    private PathNodeKind KindOf(PathNode node)
    {
        if (node is not { Before: { } before, After: { } after }) return PathNodeKind.Corner;
        var (inX, inY) = (node.Point.X - before.X, node.Point.Y - before.Y);
        var (outX, outY) = (after.X - node.Point.X, after.Y - node.Point.Y);
        var lengths = Math.Sqrt((inX * inX + inY * inY) * (outX * outX + outY * outY));
        if (lengths <= 0) return PathNodeKind.Corner;
        var straight = Math.Abs(inX * outY - inY * outX) <= SameDirection * lengths && inX * outX + inY * outY > 0;
        return straight ? PathNodeKind.Smooth : PathNodeKind.Corner;
    }

    private IEnumerable<(PathNode From, PathNode To)> Joins(PathFigure figure)
    {
        for (var index = 1; index < figure.Nodes.Count; index++) yield return (figure.Nodes[index - 1], figure.Nodes[index]);
        if (figure.Closed && figure.Nodes.Count > 1) yield return (figure.Nodes[^1], figure.Nodes[0]);
    }

    private IEnumerable<MotionPoint> Join(PathNode from, PathNode to)
    {
        if (from.After is null && to.Before is null) return [new MotionPoint(to.Point.X, to.Point.Y)];
        var (first, second) = (from.After ?? from.Point, to.Before ?? to.Point);
        return Enumerable.Range(1, CurveSamples).Select(step => (double)step / CurveSamples).Select(t => new MotionPoint(
            Cubic(from.Point.X, first.X, second.X, to.Point.X, t),
            Cubic(from.Point.Y, first.Y, second.Y, to.Point.Y, t)));
    }

    private void Append(StringBuilder text, string command, params ReadOnlySpan<ShapePoint> points)
    {
        text.Append(command).Append(' ');
        foreach (var point in points) text.Append(Number(point.X)).Append(' ').Append(Number(point.Y)).Append(' ');
    }

    private string Number(double value) => (Math.Round(value, Decimals) + 0.0).ToString("0.#####", CultureInfo.InvariantCulture);

    private bool Meet(ShapePoint a, ShapePoint b) => Math.Abs(a.X - b.X) <= SamePlace && Math.Abs(a.Y - b.Y) <= SamePlace;

    private double Cubic(double p0, double p1, double p2, double p3, double t)
    {
        var u = 1 - t;
        return u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
    }

    private double Distance(MotionPoint a, MotionPoint b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
}

public static class MotionPathPresets
{
    public const string Custom = "ooxml-0";
}
