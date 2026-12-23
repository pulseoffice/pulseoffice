using PulseOffice.Document.Tables;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Editing.Tables;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round367MergeCellsTests
{
    private readonly Fixture _fixture = new();

    [Fact]
    public void A_caret_in_an_already_merged_cell_offers_no_merge()
    {
        _fixture.Editor.InsertTable(_fixture.Document, _fixture.History, new DocumentPosition(_fixture.First.Id, 0), 2, 2);
        var table = _fixture.Document.Body.Blocks.OfType<TableBlock>().Single();
        var grid = new TableGrid(_fixture.Tree);
        var selections = new TableSelections(new TableEditing(_fixture.Stories, _fixture.Deletion, _fixture.Tree), grid, new TableSpans());
        var editing = new TableCellEditing(grid, new TableCellFactory());
        var first = table.Cell(0, 0).Content.Blocks.OfType<ParagraphBlock>().First();
        var second = table.Cell(0, 1).Content.Blocks.OfType<ParagraphBlock>().First();
        var both = selections.Select(_fixture.Document, new DocumentPosition(first.Id, 0), new DocumentPosition(second.Id, 0))!;
        Assert.True(editing.CanMerge(both));

        editing.Merge(_fixture.Document, _fixture.History, both);
        var caret = selections.Select(_fixture.Document, new DocumentPosition(first.Id, 0), new DocumentPosition(first.Id, 0))!;

        Assert.False(editing.CanMerge(caret));
    }
}
