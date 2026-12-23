using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts.Plots;

public sealed class ScatterPlot : ChartPlotBase
{
    private readonly ChartSeriesStroke _strokes = new();

    public override bool Handles(ChartType type) => type is
        ChartType.Scatter or ChartType.ScatterWithLines or ChartType.Bubble;

    public override bool KeepsGaps => true;

    public override PlotScale? ValueAxis(ChartFrame frame) => Layout(frame)?.Vertical;

    public override PlotScale? SeriesScale(ChartFrame frame, int series) => Layout(frame)?.Vertical;

    public override bool HasCategoryAxis(ChartType type) => false;

    public override PlotScale? CategoryValueAxis(ChartFrame frame) => Layout(frame)?.Horizontal;

    public override IReadOnlyList<ChartLegendItem> Legend(ChartDefinition definition, ChartData data) =>
        _lanes.Of(definition.Type, data) is { } lanes
            ? [.. lanes.Plotted.Select(plotted => new ChartLegendItem(data.Series[plotted.Series].Name, Colour(data, plotted.Series)))]
            : [];

    public override IEnumerable<ChartDataLabel> DataLabels(ChartFrame frame)
    {
        if (Layout(frame) is not { } layout) yield break;
        var horizontalValues = layout.Lanes.X;
        foreach (var plotted in layout.Lanes.Plotted)
        {
            var series = frame.Data.Series[plotted.Series];
            for (var point = 0; point < series.Values.Count && point < horizontalValues.Count; point++)
                if (double.IsFinite(horizontalValues[point]) && double.IsFinite(series.Values[point]))
                    yield return new ChartDataLabel(new Point(layout.Horizontal.Position(horizontalValues[point]), layout.Vertical.Position(series.Values[point])), series.Values[point])
                    { Series = plotted.Series, Index = point, Across = horizontalValues[point] };
        }
    }

    public override void Draw(ChartFrame frame)
    {
        if (Layout(frame) is not { } layout) return;

        var horizontalValues = layout.Lanes.X;
        var bubble = frame.Definition.Type is ChartType.Bubble;

        foreach (var plotted in layout.Lanes.Plotted)
        {
            var series = frame.Data.Series[plotted.Series];
            var sizes = bubble && plotted.Size is { } sizeLane ? frame.Data.Series[sizeLane].Values : [];
            var largest = Largest(sizes);
            var format = frame.Definition.SeriesFormat(plotted.Series);
            var points = new List<(Point Point, int Index)>();

            for (var point = 0; point < series.Values.Count && point < horizontalValues.Count; point++)
            {
                if (!double.IsFinite(horizontalValues[point]) || !double.IsFinite(series.Values[point])) continue;
                points.Add((new Point(
                    layout.Horizontal.Position(horizontalValues[point]),
                    layout.Vertical.Position(series.Values[point])), point));
            }

            if (frame.Definition.Type is ChartType.ScatterWithLines && points.Count > 1)
            {
                var geometry = new StreamGeometry();

                using (var sink = geometry.Open())
                {
                    sink.BeginFigure(points[0].Point, false);
                    foreach (var next in points.Skip(1)) sink.LineTo(next.Point);
                    sink.EndFigure(false);
                }

                frame.Context.DrawGeometry(null, _strokes.Pen(Brush(frame.Data, plotted.Series), format, 1.6), geometry);
            }

            foreach (var (centre, source) in points)
            {
                var radius = PointRadius;

                if (largest > 0 && source < sizes.Count && double.IsFinite(sizes[source]))
                    radius = Radius(sizes[source], largest);

                var brush = PointBrush(frame.Definition, frame.Data, plotted.Series, source, 0.75);
                if (bubble || format.Marker == MarkerSymbol.Automatic) frame.Context.DrawEllipse(brush, null, centre, radius, radius);
                else _strokes.Marker(frame.Context, brush, format, centre, radius);
            }
        }
    }

    private const double SmallestBubble = 4;

    private const double PointRadius = 3.5;

    private const double PointMargin = PointRadius + 1.5;

    private const double BubbleGrowth = 14;

    private double Largest(IReadOnlyList<double> sizes) => sizes.Where(double.IsFinite).Select(Math.Abs).DefaultIfEmpty(0).Max();

    private double Radius(double size, double largest) => SmallestBubble + BubbleGrowth * Math.Sqrt(Math.Abs(size) / largest);

    private ScatterLayout? Layout(ChartFrame frame)
    {
        if (_lanes.Of(frame.Definition.Type, frame.Data) is not { } lanes) return null;

        var horizontalValues = lanes.X.Where(double.IsFinite).ToList();
        if (horizontalValues.Count == 0) return null;

        var values = lanes.Plotted.SelectMany(plotted => frame.Data.Series[plotted.Series].Values).Where(double.IsFinite).ToList();
        if (values.Count == 0) return null;

        var margin = frame.Definition.Type is ChartType.Bubble && lanes.Plotted.Any(plotted => plotted.Size is not null) ? SmallestBubble + BubbleGrowth : PointMargin;
        return new ScatterLayout(
            Scaled(Padded(horizontalValues.Min(), horizontalValues.Max(), frame.Plot.X, frame.Plot.Right, margin), frame.Definition.CategoryAxis),
            Scaled(Padded(values.Min(), values.Max(), frame.Plot.Bottom, frame.Plot.Y, margin), frame.Definition.ValueAxis),
            lanes);
    }

    private PlotScale Padded(double minimum, double maximum, double from, double to, double margin)
    {
        var scale = PlotScale.Nice(minimum, maximum, from, to);
        var length = Math.Abs(to - from);
        if (margin <= 0 || length <= margin * 2 || !(scale.Range > 0)) return scale;
        var perPixel = (maximum - minimum is > 0 and var spread ? spread : scale.Range) / (length - margin * 2);
        return PlotScale.Nice(minimum - margin * perPixel, maximum + margin * perPixel, from, to);
    }

    private readonly XyChartLanes _lanes = new();

    private sealed record ScatterLayout(PlotScale Horizontal, PlotScale Vertical, XyLanes Lanes);
}
