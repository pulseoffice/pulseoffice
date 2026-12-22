using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class DensityBatteryFixTests
{
    private static readonly TextCatalog Texts = new(UiLanguage.English);

    [Fact]
    public Task An_overflowing_strip_shows_its_arrows_and_scrolls_by_wheel_steps() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        for (var index = 0; index < 12; index++) row.Children.Add(new Border { Width = 100, Height = 20 });
        var strip = new OverflowStrip(row, "back", "forward") { Width = 300, Height = 30 };
        var window = new Window { Content = strip, Width = 300, Height = 40 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(strip.Overflows);
        Assert.Contains(strip.Children.OfType<GlyphButton>(), button => button.IsVisible);
        strip.Reveal(row.Children[^1]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(strip.Scroller.Offset.X > 0);
        strip.ScrollBy(-1e6);
        Assert.Equal(0, strip.Scroller.Offset.X);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_menu_hanging_from_the_menu_bar_gets_the_room_below_it() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var anchor = new Border { Height = 30, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
        var window = new Window { Content = anchor, Width = 400, Height = 500 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var room = new MenuRoom();
        Assert.Equal(500 - 30 - 8, room.Below(anchor), 1);
        Assert.Equal(500 - 16, room.Within(anchor), 1);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_nested_submenu_gets_the_room_of_the_window_not_of_its_parent_menu() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var anchor = new Button { Height = 20 };
        var popup = new Avalonia.Controls.Primitives.Popup { Child = new Border { Height = 150, Child = anchor } };
        var host = new Border { Height = 20 };
        var window = new Window { Content = new StackPanel { Children = { host, popup } }, Width = 400, Height = 500 };
        window.Show();
        popup.PlacementTarget = host;
        popup.IsOpen = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(500 - 16, new MenuRoom().Within(anchor), 1);
        popup.IsOpen = false;
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_side_panel_width_stays_within_its_limits_and_follows_the_density() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var panel = new SidePanelView(Texts) { PanelWidth = 10 };
        Assert.Equal(SidePanelView.NarrowestWidth, panel.PanelWidth);
        panel.PanelWidth = 1e4;
        Assert.Equal(SidePanelView.WidestWidth, panel.PanelWidth);
        panel.PanelWidth = 300;
        InterfaceMetrics.SetCurrent(panel, DesignTokens.For(InterfaceDensity.Touch));
        Assert.Equal(300 * DesignTokens.For(InterfaceDensity.Touch).DialogScale, panel.Width, 1);
    }, TestContext.Current.CancellationToken);
}
