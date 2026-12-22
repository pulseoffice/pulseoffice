using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round351FindAndReplayTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task Typed_text_searches_once_typing_pauses_and_enter_searches_at_once() => Session.Dispatch(() =>
    {
        var source = new Source();
        var panel = new FindPanelView(source, new TextCatalog(UiLanguage.English));
        panel.Rebuild();
        var box = panel.GetLogicalDescendants().OfType<TextBox>().First();

        box.Text = "c";
        box.Text = "ch";
        box.Text = "cha";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(panel.RefreshPending);
        Assert.Empty(source.Searches);
        panel.Go(backwards: false);
        Assert.Equal(["cha"], source.Searches);
        Assert.False(panel.RefreshPending);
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

        public string? Summarize(FindRequest request) => null;

        public string FindNext(FindRequest request) => string.Empty;

        public string ReplaceAll(FindRequest request) => string.Empty;
    }
}
