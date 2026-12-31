using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts.Plots;

public sealed class CombinationPlot(IReadOnlyList<IChartPlot> plots, IChartCombination combination) : IChartPlot
{
    private readonly CategoryPointPlot _points = new();

    public bool Handles(ChartType type) => type is ChartType.ColumnLine;

    public bool DrawsAxes => true;

    public bool ScalesValues => true;

    public bool DrawsReversedCategories => true;

    public bool KeepsGaps => true;

    public IChartPlot For(ChartDefinition definition, int seriesCount)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new GroupedPlot(combination, [.. combination.Groups(definition, seriesCount).Select(group => new PlottedGroup(group, Painter(group.Type)))]);
    }

    public bool HasCategoryAxis(ChartType type) => true;

    public bool HorizontalAxis(ChartType type) => false;

    public PlotScale? CategoryValueAxis(ChartFrame frame) => null;

    public IReadOnlyList<ChartLegendItem> Legend(ChartDefinition definition, ChartData data) => For(definition, data.Series.Count).Legend(definition, data);

    public IEnumerable<ChartDataLabel> DataLabels(ChartFrame frame) => Resolved(frame).DataLabels(frame);

    public PlotScale? ValueAxis(ChartFrame frame) => Resolved(frame).ValueAxis(frame);

    public PlotScale? SecondaryValueAxis(ChartFrame frame) => Resolved(frame).SecondaryValueAxis(frame);

    public PlotScale? SeriesScale(ChartFrame frame, int series) => Resolved(frame).SeriesScale(frame, series);

    public void Draw(ChartFrame frame) => Resolved(frame).Draw(frame);

    private IChartPlot Resolved(ChartFrame frame) => For(frame.Definition, frame.Data.Series.Count);

    private IChartPlot Painter(ChartType type) => _points.Handles(type) ? _points : plots.First(plot => plot.Handles(type));
}

internal sealed record PlottedGroup(ChartGroup Group, IChartPlot Painter);

internal sealed class GroupedPlot(IChartCombination combination, IReadOnlyList<PlottedGroup> groups) : IChartPlot
{
    private readonly ChartAxisScaling _axisScaling = new();

    private readonly bool _horizontal = Sideways(groups, false) ?? Sideways(groups, true) ?? false;

    public bool Handles(ChartType type) => type is ChartType.ColumnLine;

    public bool DrawsAxes { get; } = groups.Count == 0 || groups.Any(plotted => plotted.Group.HasAxes);

    public bool ScalesValues => true;

    public bool DrawsReversedCategories => true;

    public bool KeepsGaps => true;

    public bool HasCategoryAxis(ChartType type) => DrawsAxes;

    public bool HorizontalAxis(ChartType type) => _horizontal;

    public bool HorizontalSecondaryAxis(ChartType type) => SecondaryHorizontal;

    public bool HorizontalSeries(ChartFrame frame, int series) => groups.Any(plotted => plotted.Group.Horizontal && plotted.Group.Series.Contains(series));

    public PlotScale? CategoryValueAxis(ChartFrame frame) => null;

    public PlotScale? ValueAxis(ChartFrame frame) => Scale(frame, false, _horizontal);

    public PlotScale? SecondaryValueAxis(ChartFrame frame) =>
        groups.Any(plotted => plotted.Group is { HasAxes: true, SecondaryAxis: true }) ? Scale(frame, true, SecondaryHorizontal) : null;

    public PlotScale? SeriesScale(ChartFrame frame, int series) =>
        groups.FirstOrDefault(plotted => plotted.Group.HasAxes && plotted.Group.Series.Contains(series)) is { } found
            ? Scale(frame, found.Group.SecondaryAxis, found.Group.Horizontal)
            : null;

    public IReadOnlyList<ChartLegendItem> Legend(ChartDefinition definition, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var items = new SortedDictionary<int, IReadOnlyList<ChartLegendItem>>();
        foreach (var plotted in groups)
        {
            var group = plotted.Group;
            if (group.IsStock) continue;
            if (plotted.Painter is PiePlot) items[group.Series[0]] = plotted.Painter.Legend(combination.Definition(group, definition), combination.Data(group, data));
            else
                foreach (var series in group.Series)
                    items[series] = [new ChartLegendItem(data.Series[series].Name, ChartColours.Resolve(data.Series[series].ColorHex, series, data.Palette))];
        }
        return [.. items.Values.SelectMany(item => item)];
    }

    public IEnumerable<ChartDataLabel> DataLabels(ChartFrame frame) =>
        groups.SelectMany(plotted => plotted.Painter.DataLabels(Framed(frame, plotted))
            .Select(label => label.Series >= 0 && label.Series < plotted.Group.Series.Count ? label with { Series = plotted.Group.Series[label.Series] } : label));

    public void Draw(ChartFrame frame)
    {
        foreach (var plotted in groups) plotted.Painter.Draw(Framed(frame, plotted));
    }

    private bool SecondaryHorizontal => Sideways(groups, true) ?? _horizontal;

    private static bool? Sideways(IReadOnlyList<PlottedGroup> groups, bool secondary)
    {
        var side = groups.Where(plotted => plotted.Group.HasAxes && plotted.Group.SecondaryAxis == secondary).Select(plotted => plotted.Group).ToList();
        return side.Count == 0 ? null : side.Any(group => group.Horizontal) && !side.Any(group => group.HasBars && !group.Horizontal);
    }

    private ChartFrame Framed(ChartFrame frame, PlottedGroup plotted)
    {
        var group = plotted.Group;
        var data = combination.Data(group, frame.Data);
        var beside = groups.Select(other => other.Group)
            .Where(other => group.HasBars && other.HasBars && other.Horizontal == group.Horizontal && other.SecondaryAxis == group.SecondaryAxis)
            .ToList();
        return frame with
        {
            Definition = combination.Definition(group, frame.Definition),
            Data = plotted.Painter.KeepsGaps ? data : data.WithoutGaps(),
            SharedValues = group.HasAxes ? Scale(frame, group.SecondaryAxis, group.Horizontal) : null,
            Lane = Math.Max(0, beside.IndexOf(group)),
            Lanes = Math.Max(1, beside.Count),
        };
    }

    private PlotScale Scale(ChartFrame frame, bool secondary, bool horizontal)
    {
        var extents = groups.Where(plotted => plotted.Group.HasAxes && plotted.Group.SecondaryAxis == secondary)
            .Select(plotted => combination.Extent(plotted.Group, frame.Data)).ToList();
        var extent = extents.Count == 0 ? new ChartExtent(0, 1) : extents.Aggregate((left, right) => left.With(right));
        var automatic = horizontal
            ? PlotScale.Nice(extent.Minimum, extent.Maximum, frame.Plot.X, frame.Plot.Right)
            : PlotScale.Nice(extent.Minimum, extent.Maximum, frame.Plot.Bottom, frame.Plot.Y);
        return _axisScaling.Apply(automatic, secondary ? frame.Definition.SecondaryValueAxis : frame.Definition.ValueAxis);
    }
}

internal sealed class CategoryPointPlot : ChartPlotBase
{
    private const double LineWidth = 2.5;
    private const double PointRadius = 3;

    private readonly ChartSeriesStroke _strokes = new();

    public override bool Handles(ChartType type) => type is ChartType.Scatter or ChartType.ScatterWithLines;

    public override bool KeepsGaps => true;

    public override bool DrawsReversedCategories => true;

    public override IEnumerable<ChartDataLabel> DataLabels(ChartFrame frame) =>
        Enumerable.Range(0, frame.Data.Series.Count).SelectMany(series => Points(frame, series)
            .Select(point => new ChartDataLabel(point.Place, frame.Data.Series[series].Values[point.Index]) { Series = series, Index = point.Index, Across = point.Across }));

    public override void Draw(ChartFrame frame)
    {
        for (var series = 0; series < frame.Data.Series.Count; series++)
        {
            var points = Points(frame, series);
            if (points.Count == 0) continue;
            var format = frame.Definition.SeriesFormat(series);
            if (frame.Definition.Type is ChartType.ScatterWithLines)
            {
                var geometry = new StreamGeometry();
                using (var sink = geometry.Open())
                {
                    sink.BeginFigure(points[0].Place, false);
                    foreach (var point in points.Skip(1)) sink.LineTo(point.Place);
                    sink.EndFigure(false);
                }
                frame.Context.DrawGeometry(null, _strokes.Pen(Brush(frame.Data, series), format, LineWidth), geometry);
            }
            foreach (var point in points)
                _strokes.Marker(frame.Context, PointBrush(frame.Definition, frame.Data, series, point.Index), format, point.Place, PointRadius);
        }
    }

    private List<(Point Place, int Index, double Across)> Points(ChartFrame frame, int series)
    {
        var categories = Categories(frame, frame.Data);
        var scale = PrimaryScale(frame, frame.Data, false);
        var source = frame.Data.Series[series];
        return
        [
            .. Enumerable.Range(0, source.Values.Count).Where(index => IsPlotted(source, index))
                .Select(index => (Index: index, Across: Position(categories, source, index)))
                .Where(point => point.Across is not null)
                .Select(point => (new Point(Along(categories, point.Across!.Value), scale.Position(source.Values[point.Index])), point.Index, point.Across!.Value)),
        ];
    }

    private double? Position(CategoryScale categories, ChartSeries series, int index)
    {
        if (series.Across is not { } across || !across.Any(double.IsFinite)) return index + 1;
        return index < across.Count && double.IsFinite(across[index]) && across[index] >= 0.5 && across[index] <= categories.Count + 0.5 ? across[index] : null;
    }

    private double Along(CategoryScale categories, double across)
    {
        var first = categories.Centre(0);
        return categories.Count < 2 ? first : first + (across - 1) * (categories.Centre(1) - first);
    }
}
