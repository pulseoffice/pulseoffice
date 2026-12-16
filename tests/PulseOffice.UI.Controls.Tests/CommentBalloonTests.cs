using Avalonia;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class CommentBalloonTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task Committing_returns_the_typed_text_and_cancelling_returns_nothing() => Session.Dispatch(async () =>
    {
        var host = new Border { Width = 200, Height = 100 };
        var window = new Window { Content = host };
        window.Show();
        var balloon = new CommentBalloon(new TextCatalog(UiLanguage.English));
        var request = new CommentBalloonRequest(new CommentPlace(host, new Rect(10, 10, 20, 20)), CommentBalloonKind.New);

        var saved = balloon.AskAsync(request);
        Assert.True(balloon.IsOpen);
        balloon.Editor!.Text = "  Check this  ";
        balloon.Commit();
        Assert.Equal("Check this", await saved);

        var dropped = balloon.AskAsync(request with { Kind = CommentBalloonKind.Edit, Text = "old" });
        Assert.Equal("old", balloon.Editor!.Text);
        balloon.Cancel();
        Assert.Null(await dropped);
        Assert.False(balloon.IsOpen);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Show_hands_over_only_committed_text() => Session.Dispatch(async () =>
    {
        var host = new Border { Width = 200, Height = 100 };
        var window = new Window { Content = host };
        window.Show();
        var balloon = new CommentBalloon(new TextCatalog(UiLanguage.English));
        var received = new List<string>();
        var request = new CommentBalloonRequest(new CommentPlace(host, new Rect(0, 0, 10, 10)), CommentBalloonKind.Reply);

        balloon.Show(request, received.Add);
        balloon.Editor!.Text = "given up";
        balloon.Cancel();
        balloon.Show(request, received.Add);
        balloon.Editor!.Text = "kept";
        balloon.Commit();
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background);

        Assert.Equal(["kept"], received);
        window.Close();
    }, CancellationToken.None);
}
