namespace PulseOffice.Charts;

public sealed record XyPlotted(int Series, int? Size);

public sealed record XyLanes(IReadOnlyList<double> X, int? XSeries, IReadOnlyList<XyPlotted> Plotted);

public interface IXyChartLanes
{
    bool Handles(ChartType type);

    XyLanes? Of(ChartType type, ChartData data);
}

public sealed class XyChartLanes : IXyChartLanes
{
    public bool Handles(ChartType type) => type is ChartType.Scatter or ChartType.ScatterWithLines or ChartType.Bubble;

    public XyLanes? Of(ChartType type, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (!Handles(type)) return null;

        var first = data.XValues is null ? 1 : 0;
        if (data.Series.Count <= first) return null;
        var x = data.XValues ?? data.Series[0].Values;
        var rest = Enumerable.Range(first, data.Series.Count - first).ToList();
        IReadOnlyList<XyPlotted> plotted = type is ChartType.Bubble
            ? [new XyPlotted(rest[0], rest.Count > 1 ? rest[1] : null)]
            : [.. rest.Select(index => new XyPlotted(index, null))];
        return new XyLanes(x, data.XValues is null ? 0 : null, plotted);
    }
}
