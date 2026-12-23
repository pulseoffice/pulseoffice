using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round384TableMergeTextTests
{
    private readonly ITableCellMerging _merging = new TableCellMerging();

    [Fact]
    public void Merging_moves_the_text_of_covered_cells_into_the_merged_cell_and_clears_them()
    {
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = "c", Sql = "s" },
            Snapshot = new DataSnapshot
            {
                Columns = [new DataColumn("A", DataValueKind.Text), new DataColumn("B", DataValueKind.Text)],
                Rows = [["ab", "cd"], ["", ""]],
            },
            CellTexts = [new TableCellText(0, 1, [new TableCellParagraph([new TableTextRun("cd") { Bold = true }])])],
        };

        var merged = _merging.Merge(table, new TableCellRange(0, 0, 1, 1));

        Assert.Equal([new TableMerge(0, 0, 2, 2)], merged.Merges);
        Assert.Equal("ab\ncd", merged.Snapshot.Rows[0][0]);
        Assert.Equal("", merged.Snapshot.Rows[0][1]);
        var rich = Assert.Single(merged.CellTexts);
        Assert.Equal((0, 0), (rich.Row, rich.Column));
        Assert.True(rich.Paragraphs[1].Runs.Single().Bold);
    }
}
