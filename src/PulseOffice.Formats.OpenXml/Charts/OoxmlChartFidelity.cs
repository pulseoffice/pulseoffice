using PulseOffice.Charts;

namespace PulseOffice.Formats.OpenXml;

public sealed class OoxmlChartFidelity
{
    private readonly ChartFamilies _families = new();

    public bool LosesType(ChartDefinition chart) =>
        !_families.IsNative(chart.Type) || chart.Type == ChartType.ColumnLine && chart.SeriesTypes?.Any(type => !_families.IsNative(type)) == true;

    public bool DropsSeriesAnalysis(ChartDefinition chart) =>
        chart.SeriesFormats is { } formats && Enumerable.Range(0, formats.Count).Any(series => !new ChartGroup(chart.SeriesType(series, formats.Count), false, []).HasAxes
            && formats[series] is { } format && (format.Trendline is not null || format.ErrorBars is not null || format.SecondaryAxis));

    public bool DropsCategoryUnits(ChartDefinition chart) =>
        chart.Type is not (ChartType.Scatter or ChartType.ScatterWithLines or ChartType.Bubble)
        && (chart.CategoryAxis.MajorUnit is not null || chart.CategoryAxis.MinorUnit is not null);

    public bool FlattensThreeDimensional(ChartDefinition chart) => chart.ThreeDimensional && !_families.KeepsThreeDimensional(chart.Type);
}
