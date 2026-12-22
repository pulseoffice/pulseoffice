using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round355FindPendingSummaryTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task The_summary_is_cleared_while_a_typed_search_is_pending() => Session.Dispatch(() =>
    {
        var panel = new FindPanelView(new Source(), new TextCatalog(UiLanguage.English));
        panel.Rebuild();
        var box = panel.GetLogicalDescendants().OfType<TextBox>().First();
        box.Text = "zz";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        panel.Refresh();
        Assert.Equal("none", panel.Summary);

        box.Text = "zzc";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(panel.RefreshPending);
        Assert.Empty(panel.Summary);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Source : IFindPanelSource
    {
        private readonly Target _target = new();

        public List<string> Searches { get; } = [];

        public IFindReplaceTarget? Target() => _target;

        public void Highlight(FindRequest request) => Searches.Add(request.Query);

        public void ClearHighlights()
        {
        }
    }

    private sealed class Target : IFindReplaceTarget
    {
        public IReadOnlyList<FindOption> Options => [];

        public string InitialQuery => string.Empty;

        public bool IsReadOnly => true;

        public bool SupportsFindNext => true;

        public string? Summarize(FindRequest request) => "none";

        public string FindNext(FindRequest request) => string.Empty;

        public string ReplaceAll(FindRequest request) => string.Empty;
    }
}
