using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round373RibbonListNameTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task The_ribbon_tab_list_name_follows_a_live_language_change() => Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var ribbon = new RibbonView(new RibbonServices(new IconCatalog(), texts, null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new CommandSlotFactory()])));
        var window = new Window { Width = 600, Height = 200, Content = ribbon };
        window.Show();
        var strip = ribbon.GetVisualDescendants().OfType<RibbonTabStrip>().Single();

        texts.Use(UiLanguage.English);

        Assert.Equal(texts.In(UiLanguage.English, "ribbon.tabs"), AutomationProperties.GetName(strip));
        window.Close();
    }, CancellationToken.None);
}
