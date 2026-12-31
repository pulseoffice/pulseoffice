namespace PulseOffice.Charts;

public interface IChartAccents
{
    ChartDefinition Coloured(ChartDefinition chart, IChartPalette palette);
}

public sealed class ChartAccents(IChartFamilyCatalog families) : IChartAccents
{
    public ChartDefinition Coloured(ChartDefinition chart, IChartPalette palette)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(palette);
        if (chart.InlineData is not { Series.Count: > 0 } data) return chart;
        if (families.FamilyOf(chart.Type) != ChartFamily.Pie)
            return chart with { SeriesColors = [.. data.Series.Select((_, index) => (string?)chart.SeriesColor(index, palette))] };
        for (var series = 0; series < data.Series.Count; series++)
            for (var point = 0; point < data.Series[series].Values.Count; point++)
            {
                var format = chart.PointFormat(series, point);
                if (format.ColorHex is null) chart = chart.WithPointFormat(series, format with { ColorHex = palette.For(point) });
            }
        return chart;
    }
}
