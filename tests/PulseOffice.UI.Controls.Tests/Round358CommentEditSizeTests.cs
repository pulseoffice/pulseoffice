using Avalonia;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round358CommentEditSizeTests
{
    [Fact]
    public Task Editing_a_comment_anchored_on_a_cell_keeps_the_new_comment_width() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 400, Height = 200 };
        var window = new Window { Content = host };
        window.Show();
        var balloon = new CommentBalloon(new TextCatalog(UiLanguage.Italian));

        _ = balloon.AskAsync(new CommentBalloonRequest(new CommentPlace(host, new Rect(10, 10, 70, 20)) { IsCommentBox = false }, CommentBalloonKind.Edit) { Text = "Controllare il totale" });
        var surface = (Border)balloon.Editor!.Parent!.Parent!;

        Assert.True(surface.Width > 200);
        balloon.Cancel();
        window.Close();
    }, CancellationToken.None);
}
