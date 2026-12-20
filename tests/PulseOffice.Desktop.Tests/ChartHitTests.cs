using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ChartHitTests(HeadlessDesktopSession desktop)
{
    private static readonly System.Globalization.CultureInfo Culture = System.Globalization.CultureInfo.InvariantCulture;

    private static ChartDefinition Chart(LegendPosition legend) => new()
    {
        Id = "c", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty, Legend = legend,
    };

    [Fact]
    public Task A_click_on_a_column_chooses_its_series() => desktop.Session.Dispatch(() =>
    {
        var data = new ChartData(["A"], [new ChartSeries("North", [10]), new ChartSeries("South", [10]), new ChartSeries("East", [10])]);
        var renderer = new ChartRenderer();
        var bounds = new Rect(0, 0, 600, 400);

        var found = new List<int>();
        for (var x = 0.0; x < 600; x += 8)
            if (renderer.HitAt(Chart(LegendPosition.Right), data, bounds, new Point(x, 300), Culture) is { Part: ChartPart.Plot, Series: { } series }
                && (found.Count == 0 || found[^1] != series))
                found.Add(series);

        Assert.Equal([0, 1, 2], found);
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Every_row_of_a_wrapped_bottom_legend_is_the_legend() => desktop.Session.Dispatch(() =>
    {
        var series = Enumerable.Range(0, 12).Select(index => new ChartSeries($"Series number {index}", [index + 1.0])).ToList();
        var data = new ChartData(["A"], series);
        var renderer = new ChartRenderer();
        var bounds = new Rect(0, 0, 420, 400);

        var rows = Enumerable.Range(0, 6).Select(row => renderer.HitAt(Chart(LegendPosition.Bottom), data, bounds, new Point(210, 400 - 2 - 18 * row - 9), Culture)).ToList();

        Assert.True(rows.Count(hit => hit.Part == ChartPart.Legend) >= 2);
        Assert.Contains(rows, hit => hit.Series is > 0);
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);
}
