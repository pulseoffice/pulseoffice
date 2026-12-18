using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class TableEdgeResizingTests
{
    private readonly ITableEdgeResizing _resizing = new TableEdgeResizing(new ColumnWidths(), new TableGeometry());

    private static DataTableObject Table() => new()
    {
        Id = "t",
        Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
        Snapshot = new DataSnapshot
        {
            Columns = [new DataColumn("A", DataValueKind.Text), new DataColumn("B", DataValueKind.Text)],
            Rows = [new object?[] { "1", "2" }],
        },
        Layout = new TableLayout { ColumnFractions = [0.5, 0.5], RowHeights = [20, 30] },
    };

    [Fact]
    public void Dragging_a_column_edge_moves_width_between_its_neighbours()
    {
        var after = _resizing.ResizeColumn(Table(), 0, 0.3);

        Assert.Equal(0.3, after.Layout.ColumnFractions[0], 6);
        Assert.Equal(0.7, after.Layout.ColumnFractions[1], 6);
    }

    [Fact]
    public void The_last_column_edge_and_unknown_rows_change_nothing()
    {
        var table = Table();

        Assert.Same(table, _resizing.ResizeColumn(table, 1, 0.3));
        Assert.Same(table, _resizing.ResizeRow(table, 5, 12));
    }

    [Fact]
    public void Dragging_a_row_edge_sets_that_row_height_with_a_floor()
    {
        Assert.Equal([20, 45], _resizing.ResizeRow(Table(), 1, 45).Layout.RowHeights);
        Assert.Equal([TableEdgeResizing.MinimumRowPoints, 30], _resizing.ResizeRow(Table(), 0, 1).Layout.RowHeights);
    }
}
