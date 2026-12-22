using System.Globalization;
using PulseOffice.Data.UI;
using PulseOffice.Exchange;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round357RangeTableTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task A_pasted_range_is_never_narrower_than_its_longest_word() => Session.Dispatch(() =>
    {
        var grid = new CellRangeContent
        {
            SheetName = "Foglio2",
            RowCount = 2,
            ColumnCount = 2,
            Rows =
            [
                [new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "PRIMOSECONDOTERZO" }, new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "x" }],
                [new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "a" }, new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "b" }],
            ],
            ColumnWidthsPoints = [20, 20],
        };
        var table = new CellGridConversions().Table(grid, "t");
        var fit = new TableWordFit(new TableCellDrafts(), new TableCellTextStyles(), new TableCellBox());

        var widened = fit.Widen(table, CultureInfo.InvariantCulture);

        var firstColumn = widened.Layout.ColumnFractions[0] * widened.NaturalSize.Width.Value / 20.0;
        Assert.True(firstColumn > 20 * 3, $"first column {firstColumn} pt");
        Assert.True(widened.NaturalSize.Width.Value > table.NaturalSize.Width.Value);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
