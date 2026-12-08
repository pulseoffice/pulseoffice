using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioCommentsFormatTests
{
    private static readonly CommandContext Open = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    [Fact]
    public Task CommentsFormatSetsFontAndSizeOfEveryCommentInOneUndoStep() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("testo");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.Change(() => scene.Services.GetRequiredService<IDocumentEditor>().AddComment(scene.Document, scene.History, DocumentRange.In(id, 0, 5), "Ada", DateTimeOffset.UnixEpoch, "nota"));
        var services = scene.Services.GetRequiredService<FolioToolServices>() with
        {
            Forms = new AnsweringForms(new Dictionary<string, object> { ["font"] = "DejaVu Serif", ["size"] = 12.0 }),
        };
        var command = new FolioToolCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), services)
            .GetCommands().Single(candidate => candidate.Id.Value == "folio.format.comments");

        command.Execute(Open, CancellationToken.None).GetAwaiter().GetResult();

        var runs = scene.Document.Comments.All.Single().Content.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Content.Runs).ToList();
        Assert.NotEmpty(runs);
        Assert.All(runs, run => Assert.Equal((12.0, "DejaVu Serif"), (run.FontSize!.Value, run.Font)));

        scene.History.Undo();

        Assert.All(scene.Document.Comments.All.Single().Content.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Content.Runs),
            run => Assert.Null(run.FontSize));
    }, CancellationToken.None);
}
