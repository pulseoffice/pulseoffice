using PulseOffice.Exchange;
using Xunit;

namespace PulseOffice.Exchange.Tests;

public sealed class Round345RangeWidthTests
{
    private static CellRangeContent Grid() => new()
    {
        SheetName = "Sheet1",
        RowCount = 2,
        ColumnCount = 2,
        ColumnWidthsPoints = [60, 120],
        Rows =
        [
            [new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "id" }, new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "name" }],
            [new ExchangeCell { Kind = ExchangeCellKind.Number, Number = 1, Text = "1" }, new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "Anna" }],
        ],
    };

    [Fact]
    public void A_pasted_table_keeps_the_proportions_of_the_sheet_columns()
    {
        var table = new CellGridConversions().Table(Grid(), "t");

        Assert.Equal([1 / 3.0, 2 / 3.0], table.Layout.ColumnFractions);
    }

    [Fact]
    public void The_html_of_a_range_carries_the_column_widths()
    {
        Assert.Contains("<col style=\"width:60pt\"><col style=\"width:120pt\">", new CellGridConversions().Html(Grid()), StringComparison.Ordinal);
    }
}
