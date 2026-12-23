using System.Globalization;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round387ChartDataGridTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");

    [Theory]
    [InlineData("1.5", 1.5)]
    [InlineData("2.25", 2.25)]
    [InlineData("1.234", 1234)]
    [InlineData("1.234.567,5", 1234567.5)]
    [InlineData("1,5", 1.5)]
    public void Group_separators_count_only_in_groups_of_three(string text, double expected)
    {
        Assert.Equal(expected, new ChartDataText().Number(text, Italian));
    }

    [Fact]
    public Task Pasting_something_that_is_no_table_says_so() => Session.Dispatch(() =>
    {
        var grid = new ChartDataGrid(new ChartData(["A"], [new ChartSeries("S1", [1])]), Italian,
            new ChartDataGridServices(new TextCatalog(UiLanguage.English), new ChartDataText(), null));

        Assert.False(grid.Paste("only one line"));
        Assert.False(string.IsNullOrEmpty(grid.Notice));

        Assert.True(grid.Paste("x;P\nr1;1"));
        Assert.Null(grid.Notice);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
