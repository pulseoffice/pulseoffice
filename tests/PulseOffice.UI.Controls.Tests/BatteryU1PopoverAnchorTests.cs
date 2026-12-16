using Avalonia;
using Avalonia.Controls;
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
}
