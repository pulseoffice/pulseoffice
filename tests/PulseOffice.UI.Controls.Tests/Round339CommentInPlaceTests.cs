using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.LogicalTree;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round339CommentInPlaceTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task Editing_in_place_covers_the_balloon_and_lets_the_committing_click_through() => Session.Dispatch(async () =>
    {
        var host = new Border { Width = 300, Height = 200 };
        var window = new Window { Content = host };
        window.Show();
        var balloon = new CommentBalloon(new TextCatalog(UiLanguage.English));
        var target = new Rect(40, 30, 120, 70);

        var asked = balloon.AskAsync(new CommentBalloonRequest(new CommentPlace(host, target), CommentBalloonKind.Edit) { Text = "old" });
        var popup = balloon.Editor!.FindLogicalAncestorOfType<Popup>()!;
        var surface = (Border)popup.Child!;

        Assert.Equal(PopupAnchor.TopLeft, popup.PlacementAnchor);
        Assert.True(popup.OverlayDismissEventPassThrough);
        Assert.Equal(target.Width, surface.Width);
        Assert.True(surface.MinHeight >= target.Height);
        balloon.Cancel();
        await asked;
        window.Close();
    }, CancellationToken.None);
}
