using Avalonia;
using PulseOffice.UI.Controls.Tables;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class TableEdgeLinesTests
{
    private readonly TableEdgeLines _lines = new();

    private static TableEdgeCell Cell(int row, int column, int rowSpan = 1, int columnSpan = 1) =>
        new(row, column, rowSpan, columnSpan, new Rect(column * 100, row * 20, columnSpan * 100, rowSpan * 20));

    [Fact]
    public void Plain_tables_have_whole_edges()
    {
        var grid = _lines.Of([Cell(0, 0), Cell(0, 1), Cell(1, 0), Cell(1, 1)], _ => 100);

        Assert.Equal([100, 200], grid.Columns.Select(line => line.Position));
        Assert.Equal([20, 40], grid.Rows.Select(line => line.Position));
        Assert.All(grid.Columns.Concat(grid.Rows), line => Assert.Empty(line.Segments));
    }

    [Fact]
    public void A_cell_merged_over_columns_interrupts_the_column_edge()
    {
        var grid = _lines.Of([Cell(0, 0), Cell(0, 1), Cell(1, 0, columnSpan: 2), Cell(2, 0), Cell(2, 1)], _ => 100);

        Assert.Equal([new TableEdgeSegment(0, 20), new TableEdgeSegment(40, 60)], grid.Columns[0].Segments);
        Assert.Empty(grid.Columns[1].Segments);
    }

    [Fact]
    public void A_cell_merged_over_rows_interrupts_the_row_edge_and_keeps_position_and_size()
    {
        var grid = _lines.Of([Cell(0, 0, rowSpan: 2), Cell(0, 1), Cell(1, 1)], _ => 100);

        Assert.Equal((20, 20), (grid.Rows[0].Position, grid.Rows[0].Size));
        Assert.Equal([new TableEdgeSegment(100, 200)], grid.Rows[0].Segments);
        Assert.Equal((40, 20), (grid.Rows[1].Position, grid.Rows[1].Size));
        Assert.Empty(grid.Rows[1].Segments);
    }

    [Fact]
    public void An_edge_crossed_by_merges_all_along_is_absent()
    {
        var grid = _lines.Of([Cell(0, 0, rowSpan: 2), Cell(0, 1, rowSpan: 2)], _ => 100);

        var row = Assert.Single(grid.Rows);
        Assert.Equal((1, 40, 20), (row.Index, row.Position, row.Size));
    }
}
