using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioMoveParagraphWithFieldsTests
{
    [Fact]
    public Task Move_Up_carries_a_paragraph_with_field_runs_and_keeps_the_caret_in_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("First");
        scene.Editor.SplitParagraph();
        scene.Type("Date  end");
        var moved = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Last();
        scene.Editor.Change(() => scene.Editor.Services.Editor.InsertField(scene.Document, scene.History, new DocumentPosition(moved.Id, 5), TextFieldKind.Date, "08/12"));
        scene.Editor.Change(() => scene.Editor.Services.Editor.InsertField(scene.Document, scene.History, new DocumentPosition(moved.Id, 6), TextFieldKind.PageNumber, "1"));
        var before = moved.Content.Runs.Select(run => (run.Text, run.Field)).ToList();
        var offset = moved.Length - 1;
        scene.Editor.PlaceCaret(new DocumentPosition(moved.Id, offset), false);
        var command = new FolioListCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), scene.Services.GetRequiredService<IListEditing>(), null!, null!, null!)
            .GetCommands().Single(each => each.Id.Value == "folio.list.moveUp");
        var context = new CommandContext(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

        Assert.True(command.IsEnabled(context));
        command.Execute(context, CancellationToken.None).GetAwaiter().GetResult();

        var paragraphs = scene.Document.Body.Blocks.OfType<ParagraphBlock>().ToList();
        Assert.Equal(moved.Id, paragraphs[0].Id);
        Assert.Equal("First", paragraphs[1].Text);
        Assert.Equal(before, paragraphs[0].Content.Runs.Select(run => (run.Text, run.Field)).ToList());
        Assert.Equal(new DocumentPosition(moved.Id, offset), scene.Editor.Caret);
        scene.History.Undo();
        Assert.Equal("First", scene.Document.Body.Blocks.OfType<ParagraphBlock>().First().Text);
    }, CancellationToken.None);
}
