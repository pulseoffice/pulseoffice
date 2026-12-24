using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Review;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ReviewPanelFilterTests
{
    [Fact]
    public Task The_date_filter_drops_old_items_and_a_chosen_author_stays_offered_when_their_items_go() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var source = new Source();
        var panel = new ReviewPanel(source, new IconCatalog(), new TextCatalog(UiLanguage.English));
        var window = new Window { Content = panel, Width = 400, Height = 500 };
        window.Show();
        panel.Show(true);
        Dispatcher.UIThread.RunJobs();
        var boxes = panel.GetVisualDescendants().OfType<PanelChoiceBox>().ToList();
        var authors = boxes[0];
        var dates = boxes[1];
        Assert.Equal(2, panel.Items.Count);

        dates.Select("7");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Anna"], panel.Items.Select(item => item.Author));
        dates.Select(string.Empty);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, panel.Items.Count);

        authors.Select("@Bruno");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Bruno"], panel.Items.Select(item => item.Author));
        source.DropBruno();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(panel.Items);
        Assert.Contains(authors.Choices, choice => choice.Key == "@Bruno");
        Assert.Equal("@Bruno", authors.Selected);
        window.Close();
    }, CancellationToken.None);

    private sealed class Source : IReviewSource
    {
        private bool _bruno = true;

        public ReviewAbilities Abilities => new(false, true, true, true);

        public IReadOnlyList<ReviewItem> Changes => [];

        public IReadOnlyList<ReviewItem> Comments =>
        [
            new("c1", ReviewItemKind.Comment, "Anna", DateTimeOffset.Now, "Recent", 0xFF2563EB),
            .. _bruno ? [new ReviewItem("c2", ReviewItemKind.Comment, "Bruno", DateTimeOffset.Now.AddDays(-40), "Old", 0xFF16A34A)] : Array.Empty<ReviewItem>(),
        ];

        public string? Current => null;

        public event EventHandler? Changed;

        public void DropBruno()
        {
            _bruno = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }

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
        }

        public void Delete(IReadOnlyList<string> ids)
        {
        }
    }
}
