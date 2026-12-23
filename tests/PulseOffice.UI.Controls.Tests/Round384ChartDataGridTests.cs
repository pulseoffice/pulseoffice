using System.Globalization;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round384ChartDataGridTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");

    private static ChartData Sample() => new(["A", "B"], [new ChartSeries("S1", [1, 2])]);

    private static ChartDataGrid Grid() =>
        new(Sample(), Italian, new ChartDataGridServices(new TextCatalog(UiLanguage.English), new ChartDataText(), null));

    [Fact]
    public void Pasted_text_becomes_categories_series_names_and_values_in_the_document_culture()
    {
        var data = new ChartDataText().Parse("\tNord\tSud\nGen\t1,5\t2\nFeb\t3\t\n", Italian)!;

        Assert.Equal(["Gen", "Feb"], data.Categories);
        Assert.Equal(["Nord", "Sud"], data.Series.Select(series => series.Name));
        Assert.Equal([1.5, 3], data.Series[0].Values);
        Assert.True(double.IsNaN(data.Series[1].Values[1]));
    }

    [Fact]
    public Task Typing_rows_and_series_changes_the_data_the_grid_returns() => Session.Dispatch(() =>
    {
        var grid = Grid();
        var changes = 0;
        grid.Changed += (_, _) => changes++;

        grid.Boxes.Single(box => box.Text == "2").Text = "7,25";
        grid.AddRow();
        grid.AddSeries();

        var data = grid.Data;
        Assert.Equal(3, data.Categories.Count);
        Assert.Equal(2, data.Series.Count);
        Assert.Equal(7.25, data.Series[0].Values[1]);
        Assert.True(changes >= 3);

        grid.RemoveSeries();
        grid.RemoveRow();
        Assert.Equal((2, 1), (grid.Data.Categories.Count, grid.Data.Series.Count));
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Pasting_a_table_replaces_the_whole_grid() => Session.Dispatch(() =>
    {
        var grid = Grid();

        Assert.True(grid.Paste("x;P;Q\nr1;1;2\nr2;3;4"));

        Assert.Equal(["r1", "r2"], grid.Data.Categories);
        Assert.Equal([2.0, 4.0], grid.Data.Series[1].Values);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
