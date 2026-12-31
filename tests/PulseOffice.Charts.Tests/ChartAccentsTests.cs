using PulseOffice.Charts;
using Xunit;

namespace PulseOffice.Charts.Tests;

public sealed class ChartAccentsTests
{
    private readonly ChartAccents _accents = new(new ChartFamilyCatalog());
    private readonly ChartColourSet _palette = new(["#111111", "#222222", "#333333"]);

    private static ChartDefinition Chart(ChartType type) => new()
    {
        Id = "c", Type = type, SourceSheet = string.Empty, SourceRange = string.Empty,
        InlineData = new ChartData(["a", "b"], [new ChartSeries("s", [1, 2]), new ChartSeries("t", [3, 4])]),
    };

    [Fact]
    public void Series_take_the_accents_and_keep_a_chosen_colour() =>
        Assert.Equal(["#111111", "#ABCDEF"], _accents.Coloured(Chart(ChartType.Column) with { SeriesColors = [null, "#ABCDEF"] }, _palette).SeriesColors);

    [Fact]
    public void Slices_take_the_accents_one_by_one()
    {
        var chart = _accents.Coloured(Chart(ChartType.Pie), _palette);

        Assert.Null(chart.SeriesColors);
        Assert.Equal(["#111111", "#222222"], new[] { 0, 1 }.Select(point => chart.PointFormat(0, point).ColorHex));
    }
}
