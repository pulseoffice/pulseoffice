using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class TableCellMergingTests
{
    private readonly ITableCellMerging _merging = new TableCellMerging();

    [Fact]
    public void Merging_replaces_overlapping_merges_and_split_removes_the_owner()
    {
        IReadOnlyList<TableMerge> merges = [new TableMerge(0, 0, 1, 2)];
        var merged = _merging.Merged(merges, new TableCellRange(1, 1, 0, 0));

        Assert.Equal([new TableMerge(0, 0, 2, 2)], merged);
        Assert.Equal(new TableMerge(0, 0, 2, 2), _merging.OwnerAt(merged, 1, 1));
        Assert.Empty(_merging.Split(merged, 1, 1));
    }

    [Fact]
    public void Header_and_body_cells_or_a_single_cell_cannot_merge()
    {
        Assert.False(_merging.CanMerge(new TableCellRange(TableCellFormat.HeaderRow, 0, 0, 1)));
        Assert.False(_merging.CanMerge(new TableCellRange(2, 2, 2, 2)));
    }

    [Fact]
    public void Vertical_alignment_sets_and_clears_cell_formats()
    {
        var centred = _merging.WithVerticalAlign([], new TableCellRange(0, 0, 0, 1), CellVerticalAlign.Center);
        Assert.Equal(2, centred.Count);
        Assert.Empty(_merging.WithVerticalAlign(centred, new TableCellRange(0, 0, 0, 1), CellVerticalAlign.Top));
    }
}
