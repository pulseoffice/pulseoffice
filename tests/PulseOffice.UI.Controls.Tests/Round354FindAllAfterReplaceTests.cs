using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round354FindAllAfterReplaceTests
{
    [Fact]
    public Task Replace_all_clears_the_find_all_list() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var panel = new FindPanelView(new Source(), new TextCatalog(UiLanguage.English));
        panel.Rebuild();
        panel.GetLogicalDescendants().OfType<TextBox>().First().Text = "g3";
        panel.FindAll();
        Assert.Single(panel.Found);

        panel.ReplaceAll();

        Assert.Empty(panel.Found);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Source : IFindPanelSource
    {
        private readonly Target _target = new();

        public IFindReplaceTarget? Target() => _target;

        public void Highlight(FindRequest request)
        {
        }

        public void ClearHighlights()
        {
        }
    }

    private sealed class Target : IFindReplaceTarget
    {
        public IReadOnlyList<FindOption> Options => [];

        public string InitialQuery => string.Empty;

        public bool IsReadOnly => false;

        public bool SupportsFindNext => true;

        public bool SupportsFindAll => true;

        public IReadOnlyList<FoundItem> FindAll(FindRequest request) => [new FoundItem("Big.C3", "g3", 0)];

        public string? Summarize(FindRequest request) => null;

        public string FindNext(FindRequest request) => string.Empty;

        public string ReplaceAll(FindRequest request) => "1";
    }
}
