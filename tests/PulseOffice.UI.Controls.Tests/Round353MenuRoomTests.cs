using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Popovers;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round353MenuRoomTests
{
    [Fact]
    public Task A_context_menu_is_held_to_the_room_below_where_it_opened() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var room = new MenuRoom();
        var anchor = new Border { Height = 30 };
        var window = new Window { Content = anchor, Width = 400, Height = 500 };

        Assert.True(double.IsPositiveInfinity(room.FromTop(anchor)));
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var below = room.FromTop(anchor);
        Assert.True(below >= 0);
        if (window.Screens.ScreenFromVisual(window) is { } screen)
            Assert.True(below <= screen.WorkingArea.Height / window.RenderScaling);
        window.Close();
    }, TestContext.Current.CancellationToken);
}
