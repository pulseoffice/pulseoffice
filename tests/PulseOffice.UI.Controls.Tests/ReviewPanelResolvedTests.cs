using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Review;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ReviewPanelResolvedTests
{
    [Fact]
    public Task A_resolved_comment_card_says_it_is_resolved() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.English);
        var source = new Source();
        var panel = new ReviewPanel(source, new IconCatalog(), texts);
        var window = new Window { Content = panel, Width = 400, Height = 500 };
        window.Show();
        panel.Show(true);
        Dispatcher.UIThread.RunJobs();

        source.ToggleResolved(["c1"]);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            block => block.Text?.Contains(texts["review.panel.resolved"], StringComparison.Ordinal) == true);
        window.Close();
    }, CancellationToken.None);

    private sealed class Source : IReviewSource
    {
        private bool _resolved;

        public ReviewAbilities Abilities => new(false, true, true, true);

        public IReadOnlyList<ReviewItem> Changes => [];

        public IReadOnlyList<ReviewItem> Comments => [new("c1", ReviewItemKind.Comment, "Anna", DateTimeOffset.Now, "Check", 0xFF2563EB) { Resolved = _resolved }];

        public string? Current => null;

        public event EventHandler? Changed;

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

        public void ToggleResolved(IReadOnlyList<string> ids)
        {
            _resolved = !_resolved;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Delete(IReadOnlyList<string> ids)
        {
        }
    }
}
