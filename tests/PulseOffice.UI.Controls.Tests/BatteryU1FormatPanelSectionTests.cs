using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class BatteryU1FormatPanelSectionTests
{
    private sealed class Target : IFormatTarget
    {
        public string Identity => "chart";
        public object State => 0;
        public PulseOffice.Document.Embedding.EmbeddedObject? Content => null;
        public void ChangeContent(string field, Func<PulseOffice.Document.Embedding.EmbeddedObject, PulseOffice.Document.Embedding.EmbeddedObject> change) { }
    }

    private sealed class Selection : IFormatSelection
    {
        public IFormatTarget? Current { get; } = new Target();
        public bool ReadOnly => false;
        public event EventHandler? Changed { add { } remove { } }
    }

    private sealed class ChartSections : IFormatSectionProvider
    {
        public IEnumerable<FormatSection> Sections(IFormatTarget target) =>
            [new("chartType", () => new TextBlock()), new("chartTitles", () => new TextBlock())];
    }

    [Fact]
    public Task A_requested_part_section_is_the_only_one_open() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var requests = new FormatPanelRequests();
        var panel = new FormatPanel(new FormatPanelServices(new Selection(), [new ChartSections()], new FormatEditRounds(), requests, new TextCatalog(UiLanguage.English)));
        var window = new Window { Width = 300, Height = 400, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(panel.IsExpanded("chartType"));

        requests.Request("chartTitles");

        Assert.True(panel.IsExpanded("chartTitles"));
        Assert.False(panel.IsExpanded("chartType"));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Opening_a_section_by_hand_closes_the_open_one() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var panel = new FormatPanel(new FormatPanelServices(new Selection(), [new ChartSections()], new FormatEditRounds(), new FormatPanelRequests(), new TextCatalog(UiLanguage.English)));
        var window = new Window { Width = 300, Height = 400, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel).OfType<Expander>().Last().IsExpanded = true;

        Assert.True(panel.IsExpanded("chartTitles"));
        Assert.False(panel.IsExpanded("chartType"));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
