using Avalonia;
using Avalonia.Media;

namespace PulseOffice.Sheets.UI;

public interface ISparklinePainter
{
    void Paint(DrawingContext context, Rect bounds, SparklinePoints points, SparklineKind kind, SparklineStyle style);
}

public sealed class SparklinePainter(ISparklineLayout layout) : ISparklinePainter
{
    public SparklinePainter() : this(new SparklineLayout())
    {
    }

    public void Paint(DrawingContext context, Rect bounds, SparklinePoints points, SparklineKind kind, SparklineStyle style)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var mark in layout.Marks(new SparklineArea(bounds.X, bounds.Y, bounds.Width, bounds.Height), points, kind, style))
            switch (mark)
            {
                case SparklineBlock { Area: var area }:
                    context.FillRectangle(Brush(mark.ColorHex), new Rect(area.X, area.Y, area.Width, area.Height));
                    break;
                case SparklineTrace trace:
                    context.DrawGeometry(null, new Pen(Brush(mark.ColorHex), trace.Thickness), Geometry(trace));
                    break;
                case SparklineDot dot:
                    context.DrawEllipse(Brush(mark.ColorHex), null, Place(dot.Centre), dot.Radius, dot.Radius);
                    break;
            }
    }

    private StreamGeometry Geometry(SparklineTrace trace)
    {
        var geometry = new StreamGeometry();
        using var draw = geometry.Open();
        foreach (var figure in trace.Figures)
        {
            draw.BeginFigure(Place(figure[0]), false);
            foreach (var point in figure.Skip(1)) draw.LineTo(Place(point));
            draw.EndFigure(false);
        }
        return geometry;
    }

    private Point Place(SparklinePoint point) => new(point.X, point.Y);

    private IBrush Brush(string? hex) =>
        hex is not null && Color.TryParse(hex, out var colour) ? new SolidColorBrush(colour) : Brushes.SteelBlue;
}
