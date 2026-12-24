using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Review;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round408ReviewPanelTests
{
    [Fact]
    public Task Resolve_hands_every_selected_item_of_a_thread_to_the_source_in_one_call() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var source = new Source();
        var panel = new ReviewPanel(source, new IconCatalog(), new TextCatalog(UiLanguage.English));
        panel.Show(true);
        panel.SelectAll();

        panel.Press("resolve");

        var call = Assert.Single(source.Toggled);
        Assert.Equal(["c1", "c2"], call.Order(StringComparer.Ordinal));
    }, CancellationToken.None);

    [Fact]
    public Task A_filter_that_hides_every_comment_says_so_instead_of_saying_there_are_none() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var source = new Source();
        var panel = new ReviewPanel(source, new IconCatalog(), new TextCatalog(UiLanguage.English));
        var window = new Window { Content = panel, Width = 400, Height = 500 };
        window.Show();
        panel.Show(true);
        Dispatcher.UIThread.RunJobs();

        panel.GetVisualDescendants().OfType<PanelChoiceBox>().ElementAt(1).Select("7");
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(panel.Items);
        Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), block => block.IsVisible && block.Text == "No comments match the filters");
        window.Close();
    }, CancellationToken.None);

    private sealed class Source : IReviewSource
    {
        public List<IReadOnlyList<string>> Toggled { get; } = [];

        public ReviewAbilities Abilities => new(false, true, true, true);

        public IReadOnlyList<ReviewItem> Changes => [];

        public IReadOnlyList<ReviewItem> Comments =>
        [
            new("c1", ReviewItemKind.Comment, "Anna", DateTimeOffset.Now.AddDays(-40), "Question", 0xFF2563EB),
            new("c2", ReviewItemKind.Comment, "Bruno", DateTimeOffset.Now.AddDays(-40), "Answer", 0xFF16A34A) { Depth = 1 },
        ];

        public string? Current => null;

        public event EventHandler? Changed { add { } remove { } }

        public void Go(string id)
        {
        }

        public void Accept(IReadOnlyList<string> ids)
        {
        }

        public void Reject(IReadOnlyList<string> ids)
        {
        }

        public void Reply(string id, string text)
        {
        }

        public void Edit(string id, string text)
        {
        }

        public void ToggleResolved(IReadOnlyList<string> ids) => Toggled.Add(ids);

        public void Delete(IReadOnlyList<string> ids)
        {
        }
    }
}
