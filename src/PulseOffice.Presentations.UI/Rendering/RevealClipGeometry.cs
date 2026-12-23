using Avalonia;
using Avalonia.Media;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI.Rendering;

public interface IRevealClipGeometry
{
    Geometry? For(ShapeReveal reveal, Rect bounds);
}

public sealed class RevealClipGeometry(IRevealAreas areas) : IRevealClipGeometry
{
    public Geometry? For(ShapeReveal reveal, Rect bounds)
    {
        if (areas.Of(reveal.Shape, reveal.Amount, reveal.Direction) is not { } area) return null;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.SetFillRule(area.EvenOdd ? FillRule.EvenOdd : FillRule.NonZero);
            foreach (var polygon in area.Polygons)
            {
                if (polygon.Count < 3) continue;
                context.BeginFigure(At(polygon[0], bounds), true);
                foreach (var point in polygon.Skip(1)) context.LineTo(At(point, bounds));
                context.EndFigure(true);
            }
        }
        return geometry;
    }

    private Point At((double X, double Y) point, Rect bounds) => new(bounds.X + point.X * bounds.Width, bounds.Y + point.Y * bounds.Height);
}
