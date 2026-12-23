using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Charts;

public sealed record ChartPickerRequest
{
    public required Func<ChartSettings, ChartData> Data { get; init; }

    public required ChartSettings Settings { get; init; }

    public required System.Globalization.CultureInfo Culture { get; init; }

    public bool HeaderEditable { get; init; } = true;

    public bool SeriesOrientationEditable { get; init; } = true;

    public IChartDataEditor? DataEditor { get; init; }

    public Action<ChartData>? DataEdited { get; init; }

    public PulseOffice.Charts.IChartPalette? Palette { get; init; }

    public bool SuggestsTitle => string.IsNullOrEmpty(Settings.Title);
}

public interface IChartPicker
{
    Task<ChartSettings?> ChooseAsync(ChartPickerRequest request, CancellationToken ct = default);
}

public interface IChartSampleData
{
    ChartData For(ChartFamily family);

    ChartData For(ChartFamily family, ChartType type) => For(family);
}

public sealed class ChartSampleData(ITextCatalog texts) : IChartSampleData
{
    private static readonly double[][] Values =
    [
        [10, 12, 11, 14, 13, 16],
        [14, 15, 14, 17, 16, 19],
        [8, 10, 9, 11, 11, 13],
        [12, 11, 13, 15, 14, 17],
    ];

    private readonly double[] _leaves = [12, 15, 18, 21, 23, 23, 27, 29, 31, 34, 35, 42, 46, 53];

    public ChartData For(ChartFamily family, ChartType type) => type == ChartType.StemAndLeaf
        ? new ChartData([.. _leaves.Select((_, index) => (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))],
            [new ChartSeries(texts.Format("chart.series.fallback", 1), _leaves)])
        : For(family);

    public ChartData For(ChartFamily family)
    {
        var categories = Categories(family);
        var count = family switch
        {
            ChartFamily.Pie or ChartFamily.Indicator or ChartFamily.Statistical => 1,
            ChartFamily.Financial => 4,
            ChartFamily.Hierarchy => 1,
            _ => 3,
        };

        return new ChartData(categories,
        [
            .. Values.Take(count).Select((values, index) =>
                new ChartSeries(texts.Format("chart.series.fallback", index + 1), values)),
        ]);
    }

    private IReadOnlyList<string> Categories(ChartFamily family) =>
        family == ChartFamily.Scatter ? ["1", "2", "3", "4", "5", "6"] : ["A", "B", "C", "D", "E", "F"];
}

public sealed class ChartPicker(
    IDialogService dialogs,
    IChartFamilyCatalog families,
    IChartRecommender recommender,
    IChartSampleData samples,
    ChartRenderer renderer,
    IChartSettingsMapper mapper,
    PulseOffice.UI.Icons.IIconCatalog icons,
    ITextCatalog texts,
    IChartTypeTiles tiles) : IChartPicker
{
    public Task<ChartSettings?> ChooseAsync(ChartPickerRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var view = new ChartPickerView(request,
            new ChartPickerServices(families, recommender, samples, renderer, mapper, icons, texts, tiles));

        return dialogs.ShowAsync<ChartSettings>(view,
            new DialogOptions { TitleKey = "dialog.chartGallery.title", PreferredWidth = 1060, PreferredHeight = 760 }, ct);
    }
}
