using Avalonia;
using Avalonia.Media;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;

namespace PulseOffice.UI.Controls.Printing;

public interface IGeometryReplay
{
    Action<IPageCanvas>? Replay(GeometryDrawing drawing, Matrix transform, double opacity);

    bool IsRectangle(Geometry geometry);
}

public sealed class GeometryReplay : IGeometryReplay
{
    private const double Flat = 1e-6;

    private const double OneTwip = 0.05;

    public Action<IPageCanvas>? Replay(GeometryDrawing drawing, Matrix transform, double opacity)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        if (drawing.Brush is not (null or ISolidColorBrush) || drawing.Pen is { } pen && (pen.Brush is not (null or ISolidColorBrush) || pen.DashStyle is { Dashes.Count: > 0 }))
            return null;
        var fill = Solid(drawing.Brush as ISolidColorBrush, opacity);
        var stroke = Solid(drawing.Pen?.Brush as ISolidColorBrush, opacity);
        var thickness = (drawing.Pen?.Thickness ?? 0) * Math.Sqrt(Math.Abs(transform.M11 * transform.M22 - transform.M12 * transform.M21));
        if (fill is null && (stroke is null || thickness <= 0)) return _ => { };

        if (Straight(drawing.Geometry) is { } segment)
        {
            if (stroke is not { } colour) return _ => { };
            var from = segment.Start.Transform(transform);
            var to = segment.End.Transform(transform);
            if (colour.Alpha >= 1) return canvas => canvas.DrawLine(Point(from), Point(to), colour.Colour, Twip.FromPoints(thickness));
            return Painted([new Figure([from, to], false, false, [])], null, colour, thickness);
        }

        if (Figures(drawing.Geometry, transform) is not { Count: > 0 } figures) return null;
        return Painted(figures, fill, stroke, thickness);
    }

    public bool IsRectangle(Geometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        return geometry is RectangleGeometry { RadiusX: 0, RadiusY: 0 } || Boxed(geometry) is not null;
    }

    private Action<IPageCanvas> Painted(IReadOnlyList<Figure> figures, SolidColour? fill, SolidColour? stroke, double thickness)
    {
        var points = figures.SelectMany(figure => figure.Points).ToList();
        var left = points.Min(point => point.X);
        var top = points.Min(point => point.Y);
        var width = Math.Max(OneTwip, points.Max(point => point.X) - left);
        var height = Math.Max(OneTwip, points.Max(point => point.Y) - top);
        var outline = new ShapeOutline([.. figures.Select(figure => Normalised(figure, left, top, width, height, fill is not null))]);
        var path = new PrintPath(outline, new DocumentRect(Twip.FromPoints(left), Twip.FromPoints(top), Twip.FromPoints(width), Twip.FromPoints(height)))
        {
            Fill = fill?.Colour,
            FillOpacity = fill?.Alpha ?? 1,
            Stroke = stroke?.Colour,
            StrokeOpacity = stroke?.Alpha ?? 1,
            StrokeWidth = Twip.FromPoints(stroke is null ? 0 : thickness),
        };
        return canvas => canvas.DrawPath(path);
    }

    private sealed record Figure(IReadOnlyList<Point> Points, bool Closed, bool Filled, IReadOnlyList<int> CurveStarts);

    private IReadOnlyList<Figure>? Figures(Geometry? geometry, Matrix transform)
    {
        switch (geometry)
        {
            case RectangleGeometry { RadiusX: 0, RadiusY: 0 } rectangle:
            {
                var rect = rectangle.Rect;
                return [new Figure([rect.TopLeft.Transform(transform), rect.TopRight.Transform(transform), rect.BottomRight.Transform(transform), rect.BottomLeft.Transform(transform)], true, true, [])];
            }
            case { } other when Boxed(other) is { } box:
                return [new Figure([box.TopLeft.Transform(transform), box.TopRight.Transform(transform), box.BottomRight.Transform(transform), box.BottomLeft.Transform(transform)], true, true, [])];
            case PolylineGeometry polyline:
                return polyline.Points.Count < 2 ? [] : [new Figure([.. polyline.Points.Select(point => point.Transform(transform))], polyline.IsFilled, polyline.IsFilled, [])];
            case PathGeometry path:
            {
                var figures = new List<Figure>();
                foreach (var figure in path.Figures ?? [])
                {
                    var points = new List<Point> { figure.StartPoint.Transform(transform) };
                    var curves = new List<int>();
                    foreach (var segment in figure.Segments ?? [])
                    {
                        switch (segment)
                        {
                            case Avalonia.Media.LineSegment straight:
                                points.Add(straight.Point.Transform(transform));
                                break;
                            case PolyLineSegment many:
                                points.AddRange(many.Points.Select(point => point.Transform(transform)));
                                break;
                            case BezierSegment curve:
                                curves.Add(points.Count);
                                points.Add(curve.Point1.Transform(transform));
                                points.Add(curve.Point2.Transform(transform));
                                points.Add(curve.Point3.Transform(transform));
                                break;
                            default:
                                return null;
                        }
                    }
                    figures.Add(new Figure(points, figure.IsClosed, figure.IsFilled, curves));
                }
                return figures;
            }
            default:
                return null;
        }
    }

    private (Point Start, Point End)? Straight(Geometry? geometry)
    {
        if (geometry is LineGeometry line) return (line.StartPoint, line.EndPoint);
        if (geometry is null or RectangleGeometry or PolylineGeometry or PathGeometry) return null;
        var length = geometry.ContourLength;
        if (!(length > 0) || !geometry.TryGetPointAtDistance(0, out var start) || !geometry.TryGetPointAtDistance(length, out var end)) return null;
        return Math.Abs(Distance(start, end) - length) <= Math.Max(Flat, length * 0.001) ? (start, end) : null;
    }

    private Rect? Boxed(Geometry geometry)
    {
        if (geometry is LineGeometry or RectangleGeometry or PolylineGeometry or PathGeometry) return null;
        var bounds = geometry.Bounds;
        var length = geometry.ContourLength;
        if (bounds.Width <= 0 || bounds.Height <= 0 || !geometry.TryGetPointAtDistance(0, out var start)) return null;
        var corner = new[] { bounds.TopLeft, bounds.TopRight, bounds.BottomRight, bounds.BottomLeft }.Any(point => Distance(point, start) <= 0.01);
        return corner && Math.Abs(length - 2 * (bounds.Width + bounds.Height)) <= Math.Max(0.01, length * 0.001) ? bounds : null;
    }

    private double Distance(Point first, Point second) => Math.Sqrt((first.X - second.X) * (first.X - second.X) + (first.Y - second.Y) * (first.Y - second.Y));

    private ShapeFigure Normalised(Figure figure, double left, double top, double width, double height, bool filled)
    {
        ShapePoint At(int index) => new((figure.Points[index].X - left) / width, (figure.Points[index].Y - top) / height);
        var segments = new List<ShapeSegment> { new MoveSegment(At(0)) };
        var index = 1;
        while (index < figure.Points.Count)
        {
            if (figure.CurveStarts.Contains(index))
            {
                segments.Add(new CubicSegment(At(index), At(index + 1), At(index + 2)));
                index += 3;
                continue;
            }
            segments.Add(new PulseOffice.Drawing.Shapes.LineSegment(At(index)));
            index++;
        }
        if (figure.Closed) segments.Add(CloseSegment.Instance);
        return new ShapeFigure(segments) { Filled = filled && figure.Filled };
    }

    private sealed record SolidColour(PrintColor Colour, double Alpha);

    private SolidColour? Solid(ISolidColorBrush? brush, double opacity)
    {
        if (brush is null) return null;
        var alpha = brush.Color.A / 255.0 * brush.Opacity * opacity;
        return alpha < 8 / 255.0 ? null : new SolidColour(new PrintColor(brush.Color.R, brush.Color.G, brush.Color.B), Math.Clamp(alpha, 0, 1));
    }

    private DocumentPoint Point(Point point) => new(Twip.FromPoints(point.X), Twip.FromPoints(point.Y));
}
