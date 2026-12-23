using Avalonia.Controls;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Localization;
using PulseOffice.Presentations.UI.ObjectFormatting;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckSlideStatusTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class TwoWindows(DeckWindowTarget focused, DeckWindowTarget other) : IActiveDeckContext
    {
        public DeckTarget? Target => focused.Target;

        public bool HasDeck => true;

        public IReadOnlyList<DeckWindowTarget> Windows => [focused, other];

        public event EventHandler? Changed { add { } remove { } }

        public event EventHandler<DeckWindowTarget>? WindowChanged;

        public void Attach(DeckTarget target)
        {
        }

        public void Detach(DeckTarget target)
        {
        }

        public void Reannounce(DeckTarget target) => WindowChanged?.Invoke(this, other);
    }

    private static DeckTarget Target(Presentation deck) =>
        new(deck, new DeckActions(deck, new UndoStack(), new SlideFactory(), new FakeTextCatalog()), () => deck.Slides[0], () => 0, () => { },
            _ => { }, () => false, () => null, () => [], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null);

    private static Presentation Deck(int slides)
    {
        var deck = new Presentation();
        for (var index = 0; index < slides; index++) deck.AddExisting(new Slide("s" + index, SlideLayout.Blank));
        return deck;
    }

    [Fact]
    public Task A_window_without_focus_keeps_its_own_live_slide_count() => Session.Dispatch(() =>
    {
        var (first, second) = (new Window { Content = new Border() }, new Window { Content = new Border() });
        first.Show();
        second.Show();
        var edited = Deck(1);
        var context = new TwoWindows(new((Control)first.Content!, Target(Deck(3))), new((Control)second.Content!, Target(edited)));
        var status = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), new NotificationHistory(TimeProvider.System));
        var texts = new TextCatalog(UiLanguage.English);
        var segment = new DeckSlideStatus(context, status, texts).Segment;
        var focused = status.StateIn(first, segment).Text;

        edited.AddExisting(new Slide("added", SlideLayout.Blank));
        context.Reannounce(context.Target!);

        Assert.StartsWith(texts.Format("deck.status.slide", 1, 2), status.StateIn(second, segment).Text, StringComparison.Ordinal);
        Assert.StartsWith(texts.Format("deck.status.slide", 1, 3), focused, StringComparison.Ordinal);
        Assert.Equal(focused, status.StateIn(first, segment).Text);
        first.Close();
        second.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Round380_the_status_names_the_custom_layout_of_the_slide() => Session.Dispatch(() =>
    {
        var window = new Window { Content = new Border() };
        window.Show();
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var custom = deck.Master.Template(SlideLayout.TitleAndContent) with { Id = "layout.custom.1", Name = "My layout" };
        deck.Master = deck.Master with { Layouts = [.. deck.Master.Layouts, custom] };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), custom));
        var target = new DeckWindowTarget((Control)window.Content!, Target(deck));
        var context = new TwoWindows(target, target);
        var status = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), new NotificationHistory(TimeProvider.System));
        var segment = new DeckSlideStatus(context, status, new TextCatalog(UiLanguage.English)).Segment;

        Assert.Contains("My layout", status.StateIn(window, segment).Text, StringComparison.Ordinal);
        window.Close();
    }, CancellationToken.None);
}
