using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Popovers;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class BatteryU1PopoverAnchorTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Theory]
    [InlineData(1500, 880, PlacementMode.TopEdgeAlignedRight)]
    [InlineData(20, 40, PlacementMode.BottomEdgeAlignedLeft)]
    [InlineData(1500, 40, PlacementMode.BottomEdgeAlignedRight)]
    public void A_popover_opens_towards_the_inside_of_the_window(double x, double y, PlacementMode expected) =>
        Assert.Equal(expected, PopoverPlacement.For(new Rect(x, y, 60, 20), new Size(1600, 900)));

    [Fact]
    public Task A_submenu_entry_anchors_to_the_menu_bar_item_that_opened_it() => Session.Dispatch(() =>
    {
        var entry = new MenuItem { Header = "Column width" };
        var root = new MenuItem { Header = "Format", Items = { entry } };
        _ = new Menu { Items = { root } };

        Assert.Same(root, new PromptAnchor(() => 0).OpenerOf(entry));
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task A_context_menu_entry_remembers_where_the_menu_opened_on_its_target() => Session.Dispatch(() =>
    {
        var entry = new MenuItem { Header = "Insert rows" };
        var grid = new Border { Width = 600, Height = 400, ContextMenu = new ContextMenu { Items = { entry } } };
        var window = new Window { Width = 600, Height = 400, Content = grid };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var anchor = new PromptAnchor();
        anchor.NotePress(window, new Point(150, 120));
        grid.ContextMenu!.Open(grid);
        Dispatcher.UIThread.RunJobs();

        entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        Assert.Same(grid, anchor.Recent());
        Assert.Equal(new Point(150, 120), anchor.RecentSpot());
        grid.ContextMenu.Close();
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
