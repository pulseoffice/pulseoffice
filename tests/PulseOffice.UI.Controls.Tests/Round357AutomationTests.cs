using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Accessibility;
using PulseOffice.UI.Controls.Tabs;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round357AutomationTests
{
    [Fact]
    public Task A_tab_strip_lists_every_tab_and_selects_one_for_a_screen_reader() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var tabs = new Tabs();
        var peer = new TabStripAutomationPeer(new Border(), tabs);

        var children = peer.GetChildren();

        Assert.Equal(AutomationControlType.Tab, peer.GetAutomationControlType());
        Assert.Equal(["Foglio1", "Foglio2"], children.Select(child => child.GetName()));
        Assert.All(children, child => Assert.Equal(AutomationControlType.TabItem, child.GetAutomationControlType()));
        ((TabAutomationPeer)children[0]).Select();
        Assert.Equal(0, tabs.Chosen);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Scroll_bar_buttons_are_named_in_the_interface_language() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var bar = new ScrollBar { Orientation = Avalonia.Layout.Orientation.Vertical, Height = 200, Maximum = 100, ViewportSize = 10 };
        var window = new Window { Width = 100, Height = 300, Content = bar };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        new ScrollBarAutomationNames(new TextCatalog(UiLanguage.Italian)).Name(bar);

        var named = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(bar).OfType<Control>()
            .Select(AutomationProperties.GetName).Where(name => name is { Length: > 0 }).ToList();
        Assert.DoesNotContain("Line up", named);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Tabs : ITabStripAccess
    {
        private readonly string[] _titles = ["Foglio1", "Foglio2"];

        public int Chosen { get; private set; } = 1;

        public int TabCount => _titles.Length;

        public string TabTitle(int index) => _titles[index];

        public bool IsTabSelected(int index) => index == Chosen;

        public bool IsTabShown(int index) => true;

        public void ChooseTab(int index) => Chosen = index;

        public Avalonia.Rect? BoundsOf(int index) => null;
    }
}
