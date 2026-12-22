using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round343OpaquePopoverTests
{
    [Fact]
    public Task A_popover_shown_where_popups_cannot_be_transparent_drops_its_shadow_room_and_corners() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var services = new RibbonServices(
            new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new ChoiceSlotFactory(new WcagColorContrast())]));
        var context = new RibbonBuildContext(services, _ => { });
        var anchor = new Button();
        var window = new Window { Width = 400, Height = 300, Content = anchor };
        window.Show();
        var flyout = context.Popover(() => new TextBlock { Text = "x" });

        flyout.ShowAt(anchor);
        Dispatcher.UIThread.RunJobs();

        var surface = Assert.IsType<Border>(flyout.Content);
        var root = Assert.IsAssignableFrom<TopLevel>(TopLevel.GetTopLevel(surface));
        new PulseOffice.UI.Controls.Theming.OpaquePopupSurfaces().Fit(root);
        if (root.ActualTransparencyLevel == WindowTransparencyLevel.None)
        {
            Assert.Equal(default, surface.Margin);
            Assert.Equal(default, surface.CornerRadius);
        }
        else Assert.NotEqual(default, surface.Margin);
        flyout.Hide();
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
