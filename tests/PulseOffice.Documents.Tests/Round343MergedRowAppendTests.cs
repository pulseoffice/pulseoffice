using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round343MergedRowAppendTests
{
    private readonly Fixture _f = new();

    [Fact]
    public void A_row_added_below_a_covered_cell_takes_the_format_of_the_cell_that_covers_it()
    {
        var borders = new BoxBorders { Top = new BorderLine(0.5, 0xFF000000) };
        var padding = new CellPadding(2, 2, 2, 2);
        TableCell Cell(string text, bool covered = false) => new(new BlockContainer([new ParagraphBlock(text + "p", text, "Standard")])) { Covered = covered, Borders = covered ? null : borders, Padding = covered ? null : padding };
        var merged = Cell("m");
        merged.RowSpan = 2;
        var table = new TableBlock("t1", [new TableRow([Cell("a"), merged]), new TableRow([Cell("b"), Cell(string.Empty, covered: true)])], [new Twip(1000), new Twip(1000)]);
        _f.Document.Body.Replace([table]);

        new TableEditing(_f.Stories, _f.Deletion, _f.Tree).InsertRow(_f.Document, _f.History, new TableCellLocation(table, 1, 0, _f.Document.Body), true);

        var added = table.Rows[2].Cells[1];
        Assert.False(added.Covered);
        Assert.Equal(borders, added.Borders);
        Assert.Equal(padding, added.Padding);
        Assert.Equal("Standard", added.Content.Blocks.OfType<ParagraphBlock>().Single().StyleName);
        Assert.Equal(2, merged.RowSpan);
    }
}
