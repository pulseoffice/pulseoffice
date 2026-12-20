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

    [Fact]
    public Task A_double_click_on_a_margin_balloon_opens_it_for_editing() => FolioScene.RunAsync(() =>
    {
        var balloon = new RecordingBalloon();
        var scene = new FolioScene(configure: services => services.AddSingleton<ICommentBalloon>(balloon));
        scene.Type("testo");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.Change(() => scene.Services.GetRequiredService<IDocumentEditor>().AddComment(scene.Document, scene.History, DocumentRange.In(id, 0, 5), "Ada", DateTimeOffset.UnixEpoch, "nota"));
        scene.Window.Width = 1800;
        scene.Window.Height = 1000;
        Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(scene.Window);
        var canvas = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(scene.Window).OfType<PulseOffice.Documents.UI.Canvas.FolioCanvas>().First();

        Point? at = null;
        for (var y = 0.0; y < canvas.Bounds.Height && at is null; y += 6)
            for (var x = canvas.Bounds.Width - 1; x >= 0 && at is null; x -= 6)
                if (canvas.BalloonBounds(new Point(x, y)) is { } found && canvas.TranslatePoint(found.Center, scene.Window) is { } inWindow
                    && Avalonia.Input.InputExtensions.InputHitTest(scene.Window, inWindow) is Avalonia.Visual hit
                    && (ReferenceEquals(hit, canvas) || Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(canvas, hit)))
                    at = inWindow;
        Assert.NotNull(at);

        for (var click = 0; click < 2; click++)
        {
            Avalonia.Headless.HeadlessWindowExtensions.MouseDown(scene.Window, at!.Value, Avalonia.Input.MouseButton.Left);
            Avalonia.Headless.HeadlessWindowExtensions.MouseUp(scene.Window, at!.Value, Avalonia.Input.MouseButton.Left);
        }

        Assert.Equal("nota", balloon.Request?.Text);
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
