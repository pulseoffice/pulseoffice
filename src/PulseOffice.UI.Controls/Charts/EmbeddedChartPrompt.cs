using PulseOffice.Charts;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Charts;

public interface IEmbeddedChartPrompt
{
    Task<ChartDefinition?> CreateAsync(string id, System.Globalization.CultureInfo culture, CancellationToken ct = default);

    Task<ChartDefinition?> CreateAsync(string id, System.Globalization.CultureInfo culture, IChartPalette? palette, CancellationToken ct = default);
}

public sealed class EmbeddedChartPrompt(IChartPicker charts, IChartSettingsMapper settings, ITextCatalog texts, IChartDataEditor editor) : IEmbeddedChartPrompt
{
    public Task<ChartDefinition?> CreateAsync(string id, System.Globalization.CultureInfo culture, CancellationToken ct = default) =>
        CreateAsync(id, culture, null, ct);

    public async Task<ChartDefinition?> CreateAsync(string id, System.Globalization.CultureInfo culture, IChartPalette? palette, CancellationToken ct = default)
    {
        var data = Sample();
        var choice = await charts.ChooseAsync(new ChartPickerRequest
        {
            Data = _ => data,
            Culture = culture,
            Settings = new ChartSettings { Type = ChartType.Column, Title = texts["chart.sample.title"] },
            HeaderEditable = false,
            SeriesOrientationEditable = false,
            DataEditor = editor,
            DataEdited = edited => data = edited,
            Palette = palette,
        }, ct).ConfigureAwait(true);
        if (choice is null) return null;
        return settings.Apply(new ChartDefinition
        {
            Id = id,
            Type = choice.Type,
            SourceSheet = string.Empty,
            SourceRange = string.Empty,
            InlineData = data,
        }, choice with { SourceRange = null });
    }

    private ChartData Sample() => new(
        texts["chart.sample.categories"].Split(';'),
        [
            new ChartSeries(texts.Format("chart.series.fallback", 1), [12, 19, 14, 22]),
            new ChartSeries(texts.Format("chart.series.fallback", 2), [8, 11, 9, 15]),
        ]);
}
