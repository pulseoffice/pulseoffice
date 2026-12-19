namespace PulseOffice.Charts;

public sealed record ChartSettings
{
    public required ChartType Type { get; init; }

    public string? Title { get; init; }

    public LegendPosition Legend { get; init; } = LegendPosition.Right;

    public bool FirstRowIsHeader { get; init; } = true;

    public bool SeriesInColumns { get; init; } = true;

    public string? CategoryAxisTitle { get; init; }

    public string? ValueAxisTitle { get; init; }

    public bool ShowDataLabels { get; init; }

    public bool ShowGridLines { get; init; } = true;

    public string? SourceRange { get; init; }

    public IReadOnlyList<ChartSeriesSource>? SeriesSources { get; init; }

    public ChartAxisScale ValueAxisScale { get; init; } = ChartAxisScale.Automatic;

    public ChartAxisScale CategoryAxisScale { get; init; } = ChartAxisScale.Automatic;

    public ChartAxisScale SecondaryValueAxisScale { get; init; } = ChartAxisScale.Automatic;

    public ChartDataLabelOptions DataLabels { get; init; } = ChartDataLabelOptions.ValuesOnly;

    public IReadOnlyList<ChartSeriesFormat>? SeriesFormats { get; init; }

    public int SeriesCount { get; init; }

    public ChartPieSplit PieSplit { get; init; } = ChartPieSplit.Automatic;

    public ChartStatisticalLayout Statistical { get; init; } = ChartStatisticalLayout.Automatic;
}

public interface IChartSettingsMapper
{
    ChartSettings From(ChartDefinition chart);

    ChartDefinition Apply(ChartDefinition chart, ChartSettings settings);
}

public sealed class ChartSettingsMapper : IChartSettingsMapper
{
    public ChartSettings From(ChartDefinition chart)
    {
        ArgumentNullException.ThrowIfNull(chart);

        return new ChartSettings
        {
            Type = chart.Type,
            Title = chart.ChartTitle,
            Legend = chart.Legend,
            FirstRowIsHeader = chart.FirstRowIsHeader,
            SeriesInColumns = chart.SeriesInColumns,
            CategoryAxisTitle = chart.CategoryAxisTitle,
            ValueAxisTitle = chart.ValueAxisTitle,
            ShowDataLabels = chart.ShowDataLabels,
            ShowGridLines = chart.ShowGridLines,
            SourceRange = string.IsNullOrEmpty(chart.SourceRange) ? null : chart.SourceRange,
            SeriesSources = chart.SeriesSources,
            ValueAxisScale = chart.ValueAxis,
            CategoryAxisScale = chart.CategoryAxis,
            SecondaryValueAxisScale = chart.SecondaryValueAxis,
            DataLabels = chart.DataLabels,
            SeriesFormats = chart.SeriesFormats is { Count: > 0 } formats
                ? Enumerable.Range(0, formats.Count).Select(chart.SeriesFormat).ToArray()
                : null,
            PieSplit = chart.PieSplit,
            Statistical = chart.Statistical,
        };
    }

    public ChartDefinition Apply(ChartDefinition chart, ChartSettings settings)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(settings);

        var formatted = Formatted(chart, settings);
        return formatted with
        {
            Type = settings.Type,
            ChartTitle = Clean(settings.Title),
            Legend = settings.Legend,
            FirstRowIsHeader = settings.FirstRowIsHeader,
            SeriesInColumns = settings.SeriesInColumns,
            CategoryAxisTitle = Clean(settings.CategoryAxisTitle),
            ValueAxisTitle = Clean(settings.ValueAxisTitle),
            ShowDataLabels = settings.ShowDataLabels,
            ShowGridLines = settings.ShowGridLines,
            SourceRange = Clean(settings.SourceRange) ?? chart.SourceRange,
            SeriesSources = settings.SeriesSources is { Count: > 0 } sources ? sources : null,
            ValueAxis = Normalized(settings.ValueAxisScale),
            CategoryAxis = Normalized(settings.CategoryAxisScale),
            SecondaryValueAxis = Normalized(settings.SecondaryValueAxisScale),
            DataLabels = settings.DataLabels.IsValuesOnly ? ChartDataLabelOptions.ValuesOnly : settings.DataLabels,
            PieSplit = settings.PieSplit.IsAutomatic ? ChartPieSplit.Automatic : settings.PieSplit,
            Statistical = settings.Statistical.IsAutomatic ? ChartStatisticalLayout.Automatic : settings.Statistical,
        };
    }

    private ChartAxisScale Normalized(ChartAxisScale scale) =>
        scale.IsAutomatic ? ChartAxisScale.Automatic : scale;

    private ChartDefinition Formatted(ChartDefinition chart, ChartSettings settings)
    {
        if (settings.SeriesFormats is not { } formats) return chart;
        var result = chart;
        for (var series = 0; series < formats.Count; series++)
        {
            var current = result.SeriesFormat(series);
            var chosen = formats[series] ?? ChartSeriesFormat.Plain;
            var edited = current with
            {
                LineWidthPoints = chosen.LineWidthPoints,
                Dash = chosen.Dash,
                Marker = chosen.Marker,
                MarkerSize = chosen.MarkerSize,
                SecondaryAxis = chosen.SecondaryAxis,
                Trendline = chosen.Trendline,
                ErrorBars = chosen.ErrorBars,
            };
            if (edited != current) result = result.WithSeriesFormat(series, edited);
        }
        return result;
    }

    private string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
