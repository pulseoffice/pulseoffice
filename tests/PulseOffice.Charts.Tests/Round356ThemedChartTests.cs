using Xunit;

namespace PulseOffice.Charts.Tests;

public sealed class Round356ThemedChartTests
{
    private static readonly ChartData Data = new(["A", "B"], [new ChartSeries("S1", [1, 2]) { ColorHex = "#2563EB" }, new ChartSeries("S2", [3, 4])]);

    [Fact]
    public void Series_without_an_own_colour_take_the_theme_accents_and_explicit_colours_win()
    {
        var palette = new AccentChartPalette([0xFFE76F51, 0xFFF4A261]);
        var chart = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty, SeriesColors = [null, "#112233"] };

        var themed = chart.Themed(Data, palette);

        Assert.Equal("#E76F51", themed.Series[0].ColorHex);
        Assert.Equal("#112233", themed.Series[1].ColorHex);
        Assert.Equal(palette.Colours, themed.Palette!.Colours);
    }

    [Fact]
    public void Accent_palette_wraps_around_its_accents() =>
        Assert.Equal("#F4A261", new AccentChartPalette([0xFFE76F51, 0xFFF4A261]).For(3));
}
