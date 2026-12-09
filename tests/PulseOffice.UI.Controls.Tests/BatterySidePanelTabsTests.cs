using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class BatterySidePanelTabsTests
{
    [Fact]
    public Task Page_tabs_fit_a_narrow_panel_instead_of_running_off_its_edge() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var tabs = new PageTabStrip(DesignTokens.For(InterfaceDensity.Compact), ["Navigatore", "Transizione", "Cronologia delle modifiche"], 2);
        var window = new Window { Width = 200, Height = 100, Content = tabs };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        for (var index = 0; index < 3; index++)
            Assert.True(tabs.BoundsOf(index) is { } bounds && bounds.X >= 0 && bounds.Right <= tabs.Bounds.Width + 0.5, $"tab {index}: {tabs.BoundsOf(index)}");
        Assert.False(tabs.CanScrollForward);
        window.Close();
    }, CancellationToken.None);
}
