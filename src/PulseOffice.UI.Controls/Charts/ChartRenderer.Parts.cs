using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts.Plots;

namespace PulseOffice.UI.Controls.Charts;

public enum ChartPart { None, Title, Legend, CategoryAxis, ValueAxis, Plot }

public sealed record ChartHit(ChartPart Part, int? Series = null);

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

    public ChartHit HitAt(ChartDefinition definition, ChartData data, Rect bounds, Point point, System.Globalization.CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(culture);
        if (!bounds.Contains(point) || data.IsEmpty || data.LostTables) return new ChartHit(PartAt(definition, bounds, point));
        var local = new Rect(0, 0, bounds.Width, bounds.Height);
        var at = point - bounds.TopLeft;
        var scale = Math.Min(1, Math.Min(local.Width / ReferenceWidth, local.Height / ReferenceHeight));
        var sized = scale is > 0 and < 1 ? new Rect(0, 0, local.Width / scale, local.Height / scale) : local;
        var sizedPoint = scale is > 0 and < 1 ? new Point(at.X / scale, at.Y / scale) : at;

        if (definition.ChartTitle is { Length: > 0 } && sizedPoint.Y < Padding + TitleHeight) return new ChartHit(ChartPart.Title);
        var coloured = definition.Coloured(data);
        var painter = _plots.FirstOrDefault(candidate => candidate.Handles(definition.Type)) ?? _fallback;
        if (!painter.KeepsGaps) coloured = coloured.WithoutGaps();
        var legend = new ChartLegendPainter(new ChartText(culture, ChartInk.Print, _numbers));
        var items = painter.Legend(definition, coloured);
        var area = ContentArea(definition, sized);
        var reserved = legend.Reserve(definition.Legend, items, area);
        var groups = painter.HasCategoryAxis(definition.Type) ? _categoryGroups.Groups(coloured) : [];
        var plot = PlotArea(definition, painter, reserved, groups.Count);
        if (area.Contains(sizedPoint) && !reserved.Contains(sizedPoint) && definition.Legend != LegendPosition.None && items.Count > 0)
            return new ChartHit(ChartPart.Legend, legend.ItemAt(definition.Legend, items, area, plot, sized, sizedPoint) is { } item ? SeriesOf(items[item], coloured) : null);
        if (plot.Contains(sizedPoint)) return new ChartHit(ChartPart.Plot, SeriesUnder(definition, data, local, at, items, coloured, culture));
        var part = PartAt(definition, local, at);
        return new ChartHit(part == ChartPart.Legend ? ChartPart.None : part);
    }

    private static int? SeriesOf(ChartLegendItem item, ChartData data)
    {
        for (var index = 0; index < data.Series.Count; index++)
            if (string.Equals(data.Series[index].Name, item.Name, StringComparison.Ordinal)) return index;
        return data.Series.Count == 1 ? 0 : null;
    }

    private const int ColourTolerance = 48;

    private int? SeriesUnder(ChartDefinition definition, ChartData data, Rect local, Point at, IReadOnlyList<ChartLegendItem> items, ChartData coloured, System.Globalization.CultureInfo culture)
    {
        if (coloured.Series.Count == 1) return 0;
        var size = new PixelSize(Math.Max(1, (int)Math.Ceiling(local.Width)), Math.Max(1, (int)Math.Ceiling(local.Height)));
        var x = (int)at.X;
        var y = (int)at.Y;
        if (x < 0 || y < 0 || x >= size.Width || y >= size.Height) return null;
        using var frame = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
        using (var context = frame.CreateDrawingContext())
            Render(context, definition, data, local, ChartRenderMode.Full, culture);
        var pixel = new byte[4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixel, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect(x, y, 1, 1), handle.AddrOfPinnedObject(), 4, 4);
        }
        finally
        {
            handle.Free();
        }
        int? best = null;
        var distance = int.MaxValue;
        for (var index = 0; index < items.Count; index++)
        {
            var colour = items[index].Colour;
            var off = Math.Abs(colour.R - pixel[2]) + Math.Abs(colour.G - pixel[1]) + Math.Abs(colour.B - pixel[0]);
            if (off >= distance || off > ColourTolerance) continue;
            distance = off;
            best = index;
        }
        return best is { } found ? SeriesOf(items[found], coloured) : null;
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
