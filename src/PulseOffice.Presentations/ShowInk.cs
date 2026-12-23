using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Presentations;

public sealed record ShowInkStroke(IReadOnlyList<DocumentPoint> Points, string ColorHex, Twip Width, double Opacity);

public interface IShowInkShapes
{
    ObjectElement? Shape(string id, ShowInkStroke stroke, int zOrder);
}

public sealed class ShowInkShapes : IShowInkShapes
{
    public ObjectElement? Shape(string id, ShowInkStroke stroke, int zOrder)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (stroke.Points.Count == 0) return null;

        var left = stroke.Points.Min(point => point.X.Value);
        var top = stroke.Points.Min(point => point.Y.Value);
        var width = Math.Max(1, stroke.Points.Max(point => point.X.Value) - left);
        var height = Math.Max(1, stroke.Points.Max(point => point.Y.Value) - top);
        var points = stroke.Points.Count == 1 ? [stroke.Points[0], stroke.Points[0]] : stroke.Points;
        var nodes = points.Select(point => new PathNode(new ShapePoint((point.X.Value - left) / (double)width, (point.Y.Value - top) / (double)height))).ToList();

        return new ObjectElement
        {
            Id = id,
            ZOrder = zOrder,
            Bounds = new DocumentRect(new Twip(left), new Twip(top), new Twip(width), new Twip(height)),
            Content = new FreeformObject
            {
                Id = id,
                Path = new FreeformPath([new PathFigure(nodes)]),
                Style = ShapeStyle.Default with
                {
                    Fill = ShapeFill.None,
                    Line = ShapeLine.Default with { ColorHex = stroke.ColorHex, Width = stroke.Width, Opacity = stroke.Opacity, Cap = LineCapStyle.Round, Join = LineJoinStyle.Round },
                },
            },
        };
    }
}
