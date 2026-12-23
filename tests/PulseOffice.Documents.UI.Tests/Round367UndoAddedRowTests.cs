using Avalonia.Input;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round367UndoAddedRowTests
{
    [Fact]
    public Task Undoing_the_row_added_by_tab_puts_the_caret_back_in_the_last_cell() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Editor.Insert((editor, at) => editor.InsertTable(scene.Document, scene.History, at, 1, 2), "table");
        var table = scene.Document.Body.Blocks.OfType<TableBlock>().Single();
        var last = (ParagraphBlock)table.Rows[0].Cells[1].Content.Blocks[0];
        scene.Editor.Select(new DocumentPosition(last.Id, 0), new DocumentPosition(last.Id, 0));
        scene.Press(Key.Tab);
        Assert.Equal(2, table.Rows.Count);

        scene.History.Undo();

        Assert.Single(table.Rows);
        Assert.Equal(last.Id, scene.Editor.Caret.ParagraphId);
    }, CancellationToken.None);
}
