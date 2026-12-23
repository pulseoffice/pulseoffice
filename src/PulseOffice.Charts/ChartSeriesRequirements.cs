namespace PulseOffice.Charts;

public sealed record ChartSeriesRequirement(int Minimum, string? NoticeKey);

public interface IChartSeriesRequirements
{
    ChartSeriesRequirement For(ChartType type);

    bool Met(ChartType type, ChartData data);
}

public sealed class ChartSeriesRequirements : IChartSeriesRequirements
{
    private readonly ChartSeriesRequirement _any = new(1, null);

    public ChartSeriesRequirement For(ChartType type) => type switch
    {
        ChartType.StockHighLowClose => new(3, "chart.picker.needs.highLowClose"),
        ChartType.StockOpenHighLowClose or ChartType.Candlestick => new(4, "chart.picker.needs.openHighLowClose"),
        _ => _any,
    };

    public bool Met(ChartType type, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Series.Count >= For(type).Minimum;
    }
}
