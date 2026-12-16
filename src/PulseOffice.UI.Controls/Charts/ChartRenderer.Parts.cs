using Avalonia;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts;

public enum ChartPart { None, Title, Legend, CategoryAxis, ValueAxis, Plot }

public sealed partial class ChartRenderer
{
    private const double TitleHeight = 22;

    public ChartPart PartAt(ChartDefinition definition, Rect bounds, Point point)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!bounds.Contains(point)) return ChartPart.None;

        var scale = Math.Min(1, Math.Min(bounds.Width / ReferenceWidth, bounds.Height / ReferenceHeight));
        if (scale is > 0 and < 1)
        {
            bounds = new Rect(bounds.X / scale, bounds.Y / scale, bounds.Width / scale, bounds.Height / scale);
            point = new Point(point.X / scale, point.Y / scale);
        }

        if (definition.ChartTitle is { Length: > 0 } && point.Y < bounds.Y + Padding + TitleHeight) return ChartPart.Title;

        var area = ContentArea(definition, bounds);
        if (InLegend(definition.Legend, area, bounds, point)) return ChartPart.Legend;

        var painter = _plots.FirstOrDefault(candidate => candidate.Handles(definition.Type)) ?? _fallback;
        var plot = PlotArea(definition, painter, Reserved(definition.Legend, area), 0);
        if (plot.Contains(point)) return ChartPart.Plot;
        if (!painter.DrawsAxes) return ChartPart.None;

        var horizontal = painter.HorizontalAxis(definition.Type);
        var beside = point.Y >= plot.Y && point.Y <= plot.Bottom && (point.X < plot.X || point.X > plot.Right);
        var below = point.X >= plot.X && point.X <= plot.Right && point.Y > plot.Bottom;
        if (beside) return horizontal && point.X < plot.X ? ChartPart.CategoryAxis : ChartPart.ValueAxis;
        if (below) return horizontal ? ChartPart.ValueAxis : ChartPart.CategoryAxis;
        return ChartPart.None;
    }

    private static bool InLegend(LegendPosition position, Rect area, Rect bounds, Point point) => position switch
    {
        LegendPosition.None => false,
        LegendPosition.Left => point.X < area.X + ChartLegendPainter.SideWidth,
        LegendPosition.Top => point.Y < area.Y + ChartLegendPainter.RowHeight,
        LegendPosition.Bottom => point.Y > bounds.Bottom - ChartLegendPainter.RowHeight - Padding,
        _ => point.X > area.Right - ChartLegendPainter.SideWidth,
    };

    private static Rect Reserved(LegendPosition position, Rect area) => position switch
    {
        LegendPosition.None => area,
        LegendPosition.Left => new Rect(area.X + ChartLegendPainter.SideWidth, area.Y, Math.Max(area.Width - ChartLegendPainter.SideWidth, 10), area.Height),
        LegendPosition.Top => new Rect(area.X, area.Y + ChartLegendPainter.RowHeight, area.Width, Math.Max(area.Height - ChartLegendPainter.RowHeight, 10)),
        LegendPosition.Bottom => new Rect(area.X, area.Y, area.Width, Math.Max(area.Height - ChartLegendPainter.RowHeight, 10)),
        _ => new Rect(area.X, area.Y, Math.Max(area.Width - ChartLegendPainter.SideWidth, 10), area.Height),
    };
}
