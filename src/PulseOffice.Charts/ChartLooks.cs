namespace PulseOffice.Charts;

public sealed record ChartColourScheme(string Key, IReadOnlyList<string> Colours);

public sealed record ChartStylePreset(string Key, bool GridLines, bool DataLabels, LegendPosition Legend, double? LineWidthPoints, MarkerSymbol Marker);

public interface IChartLooks
{
    IReadOnlyList<ChartColourScheme> Schemes { get; }

    IReadOnlyList<ChartStylePreset> Styles { get; }

    ChartSettings Coloured(ChartSettings settings, ChartColourScheme scheme, int seriesCount);

    ChartSettings Styled(ChartSettings settings, ChartStylePreset style, int seriesCount);

    ChartSettings Switched(ChartSettings settings);
}

public sealed class ChartLooks : IChartLooks
{
    public IReadOnlyList<ChartColourScheme> Schemes { get; } =
    [
        new("colourful", ["#2563EB", "#EA580C", "#16A34A", "#9333EA", "#0891B2", "#CA8A04", "#DC2626", "#4B5563"]),
        new("warm", ["#B91C1C", "#EA580C", "#D97706", "#CA8A04", "#BE185D", "#9A3412", "#F59E0B", "#7C2D12"]),
        new("cool", ["#1D4ED8", "#0891B2", "#0D9488", "#4F46E5", "#0284C7", "#059669", "#7C3AED", "#155E75"]),
        new("blue", ["#1E3A8A", "#1D4ED8", "#3B82F6", "#60A5FA", "#93C5FD", "#1E40AF", "#2563EB", "#BFDBFE"]),
        new("green", ["#14532D", "#15803D", "#22C55E", "#4ADE80", "#86EFAC", "#166534", "#16A34A", "#BBF7D0"]),
        new("red", ["#7F1D1D", "#B91C1C", "#EF4444", "#F87171", "#FCA5A5", "#991B1B", "#DC2626", "#FECACA"]),
        new("grey", ["#111827", "#374151", "#6B7280", "#9CA3AF", "#D1D5DB", "#1F2937", "#4B5563", "#E5E7EB"]),
    ];

    public IReadOnlyList<ChartStylePreset> Styles { get; } =
    [
        new("standard", true, false, LegendPosition.Right, null, MarkerSymbol.Automatic),
        new("labelled", false, true, LegendPosition.Bottom, null, MarkerSymbol.Automatic),
        new("minimal", false, false, LegendPosition.None, null, MarkerSymbol.None),
        new("bold", true, false, LegendPosition.Top, 3, MarkerSymbol.Circle),
    ];

    public ChartSettings Coloured(ChartSettings settings, ChartColourScheme scheme, int seriesCount)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(scheme);
        return settings with { SeriesColors = [.. Enumerable.Range(0, Math.Max(0, seriesCount)).Select(index => (string?)scheme.Colours[index % scheme.Colours.Count])] };
    }

    public ChartSettings Styled(ChartSettings settings, ChartStylePreset style, int seriesCount)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(style);
        var formats = Enumerable.Range(0, Math.Max(0, seriesCount))
            .Select(index => (settings.SeriesFormats is { } kept && index < kept.Count ? kept[index] : null) ?? ChartSeriesFormat.Plain)
            .Select(format => format with { LineWidthPoints = style.LineWidthPoints, Marker = style.Marker })
            .ToArray();
        return settings with
        {
            ShowGridLines = style.GridLines,
            ShowDataLabels = style.DataLabels,
            Legend = style.Legend,
            SeriesFormats = formats,
        };
    }

    public ChartSettings Switched(ChartSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings with { SeriesInColumns = !settings.SeriesInColumns };
    }
}
