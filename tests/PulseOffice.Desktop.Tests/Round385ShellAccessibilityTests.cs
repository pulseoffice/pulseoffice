using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PulseOffice.Agent;
using PulseOffice.Agent.UI;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Accessibility;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round385ShellAccessibilityTests(HeadlessDesktopSession headless)
{
    private sealed class Recent : IRecentDocuments
    {
        private readonly List<RecentDocument> _items =
        [
            new RecentDocument("/d/A.ods", "A", DateTimeOffset.Now),
            new RecentDocument("/d/B.ods", "B", DateTimeOffset.Now),
        ];

        public IReadOnlyList<RecentDocument> Items => _items;

        public void Remember(string path, string name) => Changed?.Invoke(this, EventArgs.Empty);

        public void Forget(string path)
        {
            _items.RemoveAll(item => item.Path == path);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Clear() => _items.Clear();

        public event EventHandler? Changed;
    }

    private sealed class NoIcons : IIconCatalog
    {
        public IconGeometry? Find(string key) => null;

        public bool Contains(string key) => false;

        public IReadOnlyCollection<string> Keys => [];
    }

    [Fact]
    public Task No_start_page_button_is_announced_by_a_type_name() => headless.Session.Dispatch(() =>
    {
        var view = new StartView(new Recent(), new TextCatalog(UiLanguage.Italian), new NoIcons());
        var names = new ContentAutomationNames();

        foreach (var button in view.GetLogicalDescendants().OfType<Button>())
        {
            names.Name(button);
            var spoken = ControlAutomationPeer.CreatePeerForElement(button).GetName();
            Assert.DoesNotContain("Avalonia.", spoken ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("PulseOffice.", spoken ?? string.Empty, StringComparison.Ordinal);
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Removing_the_focused_recent_entry_keeps_the_focus_in_the_list() => headless.Session.Dispatch(() =>
    {
        var recent = new Recent();
        var view = new StartView(recent, new TextCatalog(UiLanguage.English), new NoIcons());
        var window = new Window { Width = 800, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Entry(view, "A").Focus(NavigationMethod.Tab);

        recent.Forget("/d/A.ods");
        Dispatcher.UIThread.RunJobs();

        var focused = window.FocusManager?.GetFocusedElement() as Button;
        window.Close();
        Assert.NotNull(focused);
        Assert.Equal("B", AutomationProperties.GetName(focused));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void The_agent_level_refusal_names_the_settings_page_in_the_interface_language()
    {
        var italian = new TextCatalog(UiLanguage.Italian);

        var text = new CatalogAgentLevelRefusal(italian).For("The command 'x'", AgentAccessLevel.Files, AgentAccessLevel.Edit);

        Assert.Contains(italian["settingCategory.agent"], text, StringComparison.Ordinal);
        Assert.Contains($"'{italian["setting.agent.level.choice.edit"]}'", text, StringComparison.Ordinal);
    }

    private static Button Entry(StartView view, string name) =>
        view.GetLogicalDescendants().OfType<Button>().First(button => button.Classes.Contains("startRecent") && AutomationProperties.GetName(button) == name);
}
