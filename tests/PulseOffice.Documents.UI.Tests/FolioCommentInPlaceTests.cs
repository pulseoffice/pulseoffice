using Avalonia;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioCommentInPlaceTests
{
    [Fact]
    public Task Margin_comment_text_is_edited_in_place_as_one_undo_step() => FolioScene.RunAsync(() =>
    {
        var balloon = new RecordingBalloon();
        var scene = new FolioScene(configure: services => services.AddSingleton<ICommentBalloon>(balloon));
        scene.Type("testo");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.Change(() => scene.Services.GetRequiredService<IDocumentEditor>().AddComment(scene.Document, scene.History, DocumentRange.In(id, 0, 5), "Ada", DateTimeOffset.UnixEpoch, "nota"));
        var comment = scene.Document.Comments.All.Single();

        Assert.True(scene.Services.GetRequiredService<IFolioCommentInPlace>().Edit(scene.Editor, new CommentPlace(new Border(), new Rect(0, 0, 100, 40)), comment.Id));
        Assert.Equal("nota", balloon.Request!.Text);
        balloon.Committed!("nota nuova");

        Assert.Equal("nota nuova", Text(scene));
        scene.History.Undo();
        Assert.Equal("nota", Text(scene));
        return Task.CompletedTask;
    });

    private static string Text(FolioScene scene) => ((ParagraphBlock)scene.Document.Comments.All.Single().Content.Blocks[0]).Text;

    private sealed class RecordingBalloon : ICommentBalloon
    {
        public CommentBalloonRequest? Request { get; private set; }

        public Action<string>? Committed { get; private set; }

        public bool IsOpen => false;

        public TextBox? Editor => null;

        public Task<string?> AskAsync(CommentBalloonRequest request, CancellationToken ct = default) => Task.FromResult<string?>(null);

        public void Show(CommentBalloonRequest request, Action<string> committed)
        {
            Request = request;
            Committed = committed;
        }

        public void Commit()
        {
        }

        public void Cancel()
        {
        }
    }
}
