using PulseOffice.Drawing.Shapes;
using Xunit;

namespace PulseOffice.Drawing.Tests;

public sealed class Round388PresetPolygonTests
{
    private static readonly IShapeGeometry Geometry = new ShapeGeometry();

    private static List<ShapePoint> Points(ShapeOutline outline) => [.. new SegmentEnds().Of(outline)];

    [Fact]
    public void The_hexagon_has_its_points_left_and_right_and_fills_its_frame()
    {
        var points = Points(Geometry.Outline(new ShapeObject { Id = "h", Shape = ShapeKind.Hexagon }, 200, 100));

        Assert.Contains(points, p => Math.Abs(p.X) < 1e-6 && Math.Abs(p.Y - 0.5) < 1e-6);
        Assert.Contains(points, p => Math.Abs(p.X - 1) < 1e-6 && Math.Abs(p.Y - 0.5) < 1e-6);
        Assert.Equal(2, points.Count(p => Math.Abs(p.Y) < 1e-6));
    }

    [Theory]
    [InlineData(ShapeKind.Octagon)]
    [InlineData(ShapeKind.Hexagon)]
    public void Preset_polygons_touch_every_side_of_their_frame(ShapeKind kind)
    {
        var points = Points(Geometry.Outline(kind));

        Assert.Equal(0, points.Min(p => p.X), 6);
        Assert.Equal(1, points.Max(p => p.X), 6);
        Assert.Equal(0, points.Min(p => p.Y), 6);
        Assert.Equal(1, points.Max(p => p.Y), 6);
    }
}
