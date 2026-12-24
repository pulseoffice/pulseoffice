using PulseOffice.Document.Embedding;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round405TableRowsAndScalingTests
{
    private static DataTableObject Table(params TableCellFormat[] formats) => new()
    {
        Id = "t",
        Query = new DataQuerySource { ConnectionId = "", Sql = "" },
        Snapshot = new DataSnapshot
        {
            Columns = [new("Head A", DataValueKind.Text), new("B", DataValueKind.Text)],
            Rows = [["one two three four five six seven", "x"]],
        },
        Layout = TableLayout.EvenColumns(2),
        CellFormats = formats,
    };

    [Fact]
    public void Optimal_rows_grow_for_wrapped_and_for_turned_text()
    {
        var sizing = new OptimalRowSizing();
        var wide = sizing.Apply(Table(), 2000).RowHeights;
        var narrow = sizing.Apply(Table(), 120).RowHeights;
        Assert.True(narrow[1] > wide[1] * 2);
        Assert.Equal(wide[0], narrow[0], 6);

        var turned = sizing.Apply(Table(new TableCellFormat(TableCellFormat.HeaderRow, 0, CellVerticalAlign.Top) { Direction = CellTextDirection.Up }), 2000).RowHeights;
        Assert.True(turned[0] > wide[0] + 10);
    }

    [Fact]
    public void Scaling_a_table_scales_its_fonts_rows_and_run_sizes_together()
    {
        var table = Table() with
        {
            Layout = new TableLayout { ColumnFractions = [0.5, 0.5], RowHeights = [20, 40] },
            CellTexts = [new TableCellText(0, 1, [new TableCellParagraph([new TableTextRun("x") { FontSize = 20 }])])],
        };
        var half = new TableScaling().Scaled(table, 0.5);
        Assert.Equal(5.5, half.Style.FontSize);
        Assert.Equal([10.0, 20.0], half.Layout.RowHeights);
        Assert.Equal(10, half.CellTexts.Single().Paragraphs.Single().Runs.Single().FontSize);
        Assert.Equal(table.Layout.ColumnFractions, half.Layout.ColumnFractions);
    }
}
