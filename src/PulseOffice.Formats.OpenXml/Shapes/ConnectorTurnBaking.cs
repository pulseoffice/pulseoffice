using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Formats.OpenXml;

internal sealed class ConnectorTurnBaking
{
    private readonly SegmentPoints _points = new();

    public (DocumentRect Bounds, ShapeOutline Path) Bake(DocumentRect bounds, double degrees, ShapeOutline path)
    {
        if (!double.IsFinite(degrees) || Math.Abs(degrees % 360) < 1e-9) return (bounds, path);

        double left = bounds.Left.Value, top = bounds.Top.Value, width = bounds.Width.Value, height = bounds.Height.Value;
        var centreX = left + width / 2;
        var centreY = top + height / 2;
        var radians = degrees * Math.PI / 180;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);

        ShapePoint Turn(ShapePoint point)
        {
            var dx = left + point.X * width - centreX;
            var dy = top + point.Y * height - centreY;
            return new ShapePoint(centreX + dx * cos - dy * sin, centreY + dx * sin + dy * cos);
        }

        var turned = new SegmentMapper(Turn).Map(path);
        var all = _points.Of(turned).ToList();
        if (all.Count == 0) return (bounds, path);

        var minX = Math.Round(all.Min(p => p.X));
        var minY = Math.Round(all.Min(p => p.Y));
        var spanX = Math.Round(all.Max(p => p.X)) - minX;
        var spanY = Math.Round(all.Max(p => p.Y)) - minY;

        ShapePoint Frame(ShapePoint point) => new(
            spanX < 1 ? 0 : (point.X - minX) / spanX,
            spanY < 1 ? 0 : (point.Y - minY) / spanY);

        return (new DocumentRect(new Twip((int)minX), new Twip((int)minY), new Twip((int)spanX), new Twip((int)spanY)),
            new SegmentMapper(Frame).Map(turned));
    }
}
