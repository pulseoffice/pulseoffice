using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using Xunit;

namespace PulseOffice.Exchange.Tests;

public sealed class RealisticRunTableNumberFormatTests
{
    private readonly CellGridConversions _conversions = new();

    [Fact]
    public void A_pasted_table_keeps_the_number_and_shows_its_formatted_text()
    {
        var grid = Grid(new ExchangeCell { Kind = ExchangeCellKind.Number, Number = 1234.5, Text = "€ 1.234,50", NumberFormat = "#,##0.00 \"€\"" });

        var table = _conversions.Table(grid, "t");

        Assert.Equal(DataValueKind.Number, table.Snapshot.Columns[0].Kind);
        Assert.Equal(1234.5, table.Snapshot.Rows[0][0]);
        Assert.Equal("€ 1.234,50", new TableCellIndex(table).Shown(0, 0, table.Snapshot.Rows[0][0]));
    }

    [Fact]
    public void Copying_the_table_back_gives_the_number_its_format_and_its_text()
    {
        var grid = Grid(new ExchangeCell { Kind = ExchangeCellKind.Number, Number = 1234.5, Text = "€ 1.234,50", NumberFormat = "#,##0.00 \"€\"" });

        var cell = _conversions.Grid(_conversions.Table(grid, "t"), System.Globalization.CultureInfo.InvariantCulture).At(1, 0);

        Assert.Equal((ExchangeCellKind.Number, 1234.5, "€ 1.234,50", "#,##0.00 \"€\""), (cell.Kind, cell.Number, cell.Text, cell.NumberFormat));
    }

    [Fact]
    public void An_edited_number_drops_the_stale_formatted_text()
    {
        var table = _conversions.Table(Grid(new ExchangeCell { Kind = ExchangeCellKind.Number, Number = 1234.5, Text = "€ 1.234,50" }), "t");

        Assert.Null(new TableCellIndex(table).Shown(0, 0, 99.0));
    }

    [Fact]
    public void Plainly_shown_numbers_stay_numbers()
    {
        var grid = Grid(new ExchangeCell { Kind = ExchangeCellKind.Number, Number = 12.5, Text = "12.5" });

        var table = _conversions.Table(grid, "t");

        Assert.Equal(DataValueKind.Number, table.Snapshot.Columns[0].Kind);
        Assert.Equal(12.5, table.Snapshot.Rows[0][0]);
    }

    private static CellRangeContent Grid(ExchangeCell body) => new()
    {
        SheetName = "S",
        RowCount = 2,
        ColumnCount = 1,
        Rows = [[new ExchangeCell { Kind = ExchangeCellKind.Text, Text = "Amount" }], [body]],
    };
}
