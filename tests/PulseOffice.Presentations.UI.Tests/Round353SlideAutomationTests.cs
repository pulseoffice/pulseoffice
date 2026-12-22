using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round353SlideAutomationTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task The_slide_editor_tells_screen_readers_the_slide_and_the_selected_text() => Session.Dispatch(() =>
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var slide = new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank);
        deck.AddExisting(slide);
        var title = new TextElement { Id = "t", Text = RichText.Empty(PlaceholderRole.Title).WithPlainText("Quarterly results"), Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(4), Twip.FromCentimeters(2)) };
        var texts = new FakeTextCatalog();
        texts.Add("a11y.slide.place", "Slide {0} of {1}");
        var view = new SlideView(new SlideRenderer(new PulseOffice.UI.Controls.Shapes.DrawingObjectRenderer(), texts)) { Deck = deck, Size = deck.Size };
        view.Accessible = new SlideAccessibleSelection(view, texts);
        var peer = ControlAutomationPeer.CreatePeerForElement(view);

        view.Show(slide);
        view.EnsureSelected(title);

        Assert.Equal(AutomationControlType.Pane, peer.GetAutomationControlType());
        Assert.Equal("Slide 1 of 1: Quarterly results", Assert.IsAssignableFrom<IValueProvider>(peer).Value);
    }, TestContext.Current.CancellationToken);
}
