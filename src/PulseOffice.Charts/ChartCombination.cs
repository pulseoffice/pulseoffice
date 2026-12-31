namespace PulseOffice.Charts;

public sealed record ChartGroup(ChartType Type, bool SecondaryAxis, IReadOnlyList<int> Series)
{
    public bool Horizontal => Type is ChartType.Bar or ChartType.StackedBar or ChartType.PercentStackedBar;

    public bool HasBars => Horizontal || Type is ChartType.Column or ChartType.StackedColumn or ChartType.PercentStackedColumn;

    public bool HasAxes => Type is not (ChartType.Pie or ChartType.ExplodedPie or ChartType.PieOfPie or ChartType.BarOfPie or ChartType.Doughnut or ChartType.Radar or ChartType.FilledRadar);

    public bool IsStock => Type is ChartType.StockHighLowClose or ChartType.StockOpenHighLowClose or ChartType.Candlestick;

    public bool Stacked => Type is ChartType.StackedColumn or ChartType.StackedBar or ChartType.StackedLine or ChartType.StackedArea || Percent;

    public bool Percent => Type is ChartType.PercentStackedColumn or ChartType.PercentStackedBar or ChartType.PercentStackedLine or ChartType.PercentStackedArea;
}

public sealed record ChartExtent(double Minimum, double Maximum)
{
    public ChartExtent With(ChartExtent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new ChartExtent(Math.Min(Minimum, other.Minimum), Math.Max(Maximum, other.Maximum));
    }
}

public interface IChartCombination
{
    IReadOnlyList<ChartType> SeriesTypes { get; }

    bool Combines(ChartType type);

    IReadOnlyList<ChartGroup> Groups(ChartDefinition definition, int seriesCount);

    ChartExtent Extent(ChartGroup group, ChartData data);

    ChartDefinition Definition(ChartGroup group, ChartDefinition definition);

    ChartData Data(ChartGroup group, ChartData data);
}

public sealed class ChartCombination : IChartCombination
{
    private const int StockSeries = 3;
    private const int StockSeriesWithOpen = 4;

    public IReadOnlyList<ChartType> SeriesTypes { get; } =
    [
        ChartType.Column, ChartType.StackedColumn, ChartType.PercentStackedColumn,
        ChartType.Bar, ChartType.StackedBar, ChartType.PercentStackedBar,
        ChartType.Line, ChartType.SmoothLine, ChartType.SteppedLine, ChartType.StackedLine, ChartType.PercentStackedLine,
        ChartType.Area, ChartType.StackedArea, ChartType.PercentStackedArea,
        ChartType.Pie, ChartType.ExplodedPie, ChartType.PieOfPie, ChartType.BarOfPie, ChartType.Doughnut,
        ChartType.Scatter, ChartType.ScatterWithLines,
        ChartType.StockHighLowClose, ChartType.StockOpenHighLowClose, ChartType.Candlestick,
        ChartType.Radar, ChartType.FilledRadar,
    ];

    public bool Combines(ChartType type) => SeriesTypes.Contains(type);

    public IReadOnlyList<ChartGroup> Groups(ChartDefinition definition, int seriesCount)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return
        [
            .. Enumerable.Range(0, Math.Max(0, seriesCount))
                .GroupBy(series => (Type: Drawable(definition.SeriesType(series, seriesCount)), Secondary: definition.SeriesFormat(series).SecondaryAxis))
                .Select(group => new ChartGroup(group.Key.Type, group.Key.Secondary, [.. group]))
                .Select(Complete)
                .OrderBy(group => Layer(group.Type))
                .ThenBy(group => group.SecondaryAxis),
        ];
    }

    public ChartExtent Extent(ChartGroup group, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(data);
        var lanes = group.Series.Select(series => data.Series[series].Values).ToList();
        var count = lanes.Select(values => values.Count).DefaultIfEmpty(0).Max();
        var finite = lanes.SelectMany(values => values).Where(double.IsFinite).ToList();
        if (finite.Count == 0) return new ChartExtent(0, 1);
        if (group.IsStock) return new ChartExtent(finite.Min(), finite.Max());
        if (!group.Stacked) return new ChartExtent(Math.Min(0, finite.Min()), Math.Max(0, finite.Max()));

        var low = 0.0;
        var high = 0.0;
        for (var index = 0; index < count; index++)
        {
            var values = lanes.Select(lane => index < lane.Count && double.IsFinite(lane[index]) ? lane[index] : 0).ToList();
            var total = values.Sum(Math.Abs);
            if (group.Percent) values = [.. values.Select(value => total > 0 ? value / total * 100 : 0)];
            if (group.HasBars)
            {
                low = Math.Min(low, values.Where(value => value < 0).Sum());
                high = Math.Max(high, values.Where(value => value > 0).Sum());
                continue;
            }
            var running = 0.0;
            foreach (var value in values)
            {
                running += value;
                low = Math.Min(low, running);
                high = Math.Max(high, running);
            }
        }
        return new ChartExtent(low, high > low ? high : low + 1);
    }

    public ChartDefinition Definition(ChartGroup group, ChartDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(definition);
        return definition with
        {
            Type = group.Type,
            SeriesTypes = null,
            SeriesNames = null,
            SeriesColors = null,
            SeriesSources = null,
            SeriesFormats = [.. group.Series.Select(series => definition.SeriesFormat(series) with { SecondaryAxis = false })],
            ValueAxis = group.SecondaryAxis ? definition.SecondaryValueAxis : definition.ValueAxis,
            SecondaryValueAxis = ChartAxisScale.Automatic,
        };
    }

    public ChartData Data(ChartGroup group, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(data);
        var count = Math.Max(data.Categories.Count, data.Series.Select(series => series.Values.Count).DefaultIfEmpty(0).Max());
        IChartPalette palette = (IChartPalette?)data.Palette ?? _palette;
        return data with
        {
            Categories = data.Categories.Count >= count ? data.Categories
                : [.. data.Categories, .. Enumerable.Range(data.Categories.Count, count - data.Categories.Count).Select(index => (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))],
            CategoryLevels = null,
            LabelTexts = null,
            Series = [.. group.Series.Select(series => data.Series[series] with { ColorHex = data.Series[series].ColorHex ?? palette.For(series) })],
        };
    }

    private readonly ChartPalette _palette = new();

    private ChartType Drawable(ChartType type) => Combines(type) ? type : ChartType.Column;

    private ChartGroup Complete(ChartGroup group) =>
        group.IsStock && group.Series.Count < (group.Type == ChartType.StockHighLowClose ? StockSeries : StockSeriesWithOpen)
            ? group with { Type = ChartType.Line }
            : group;

    private int Layer(ChartType type) => type switch
    {
        ChartType.Area or ChartType.StackedArea or ChartType.PercentStackedArea => 0,
        ChartType.Column or ChartType.StackedColumn or ChartType.PercentStackedColumn or ChartType.Bar or ChartType.StackedBar or ChartType.PercentStackedBar => 1,
        ChartType.Pie or ChartType.ExplodedPie or ChartType.PieOfPie or ChartType.BarOfPie or ChartType.Doughnut or ChartType.Radar or ChartType.FilledRadar => 2,
        ChartType.StockHighLowClose or ChartType.StockOpenHighLowClose or ChartType.Candlestick => 3,
        ChartType.Scatter or ChartType.ScatterWithLines => 5,
        _ => 4,
    };
}
