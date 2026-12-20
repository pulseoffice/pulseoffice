using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class SidePanelIconTabsTests(HeadlessDesktopSession desktop)
{
    private static readonly string[] Pages = ["navigator", "review", "textReview", "history", "styles", "find"];

    private static DesignTokens.Metrics Metrics => DesignTokens.For(InterfaceDensity.Compact);

    [Theory]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.French)]
    public Task Side_panel_tabs_show_the_selected_name_whole_and_the_others_as_icons(UiLanguage language) => desktop.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(language);
        var icons = new PanelIcons();
        var titles = Pages.Select(page => texts[$"panel.{page}.title"]).ToList();
        var tabs = new PageTabStrip(Metrics);
        var window = new Window { Width = 256, Height = 100, Content = tabs };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        for (var selected = 0; selected < titles.Count; selected++)
        {
            tabs.Show(titles, selected, [.. Pages.Select(page => icons.Find($"panel.page.{page}"))]);
            Dispatcher.UIThread.RunJobs();

            for (var index = 0; index < titles.Count; index++)
            {
                Assert.Equal(index != selected, tabs.ShowsIconOnly(index));
                Assert.True(tabs.BoundsOf(index) is { } bounds && bounds.Right <= 256.5, $"{titles[index]}: {tabs.BoundsOf(index)}");
            }
            var name = new FormattedText(titles[selected], System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(window.FontFamily, FontStyle.Normal, FontWeight.SemiBold), Metrics.FontSize + 0.5, Brushes.Black);
            Assert.True(tabs.BoundsOf(selected)!.Value.Width >= name.Width, $"{titles[selected]} is cut");
        }

        Assert.Contains(titles[0], Avalonia.Automation.AutomationProperties.GetHelpText(tabs), StringComparison.Ordinal);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_selected_name_that_cannot_fit_whole_turns_every_tab_into_an_icon() => desktop.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var icons = new PanelIcons();
        string[] pages = [.. Pages, .. Pages.Take(3)];
        var titles = pages.Select(page => texts[$"panel.{page}.title"]).ToList();
        var tabs = new PageTabStrip(Metrics);
        var window = new Window { Width = 256, Height = 100, Content = tabs };
        window.Show();
        tabs.Show(titles, 3, [.. pages.Select(page => icons.Find($"panel.page.{page}"))]);
        Dispatcher.UIThread.RunJobs();

        Assert.All(Enumerable.Range(0, titles.Count), index => Assert.True(tabs.ShowsIconOnly(index)));
        window.Close();
    }, TestContext.Current.CancellationToken);
}
