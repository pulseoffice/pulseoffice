using Avalonia;
using Avalonia.Controls;
using PulseOffice.Document.Commands;
using PulseOffice.Presentations;
using Xunit;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class SlideSorterStripTests
{
    [Fact]
    public void SiRicostruisconoSoloLeMiniatureCambiate()
    {
        var deck = new Presentation();
        var factory = new SlideFactory();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        for (var i = 0; i < 3; i++) deck.AddExisting(factory.Create(deck.NextId(), deck.Master, SlideLayout.TitleAndContent));
        var actions = new DeckActions(deck, new UndoStack(), factory, new FakeTextCatalog());
        var strip = new SlideSorterStrip(new Thickness(0), _ => new Border(), new DeckSectionHeaders(actions, new FakeTextCatalog(), PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact), new SlideStripLayout(), deck), new SlideStripLayout());

        strip.Update(deck, deck.Slides[0]);
        Assert.Equal(3, strip.Rebuilt);

        strip.Update(deck, deck.Slides[0]);
        Assert.Equal(0, strip.Rebuilt);

        actions.SetSlideText(deck.Slides[2], PlaceholderRole.Title, "Cambiata");
        strip.Update(deck, deck.Slides[0]);
        Assert.Equal(1, strip.Rebuilt);

        actions.AddSlide(SlideLayout.Blank, 2);
        strip.Update(deck, deck.Slides[0]);
        Assert.Equal(1, strip.Rebuilt);
        Assert.Equal(4, Assert.IsType<WrapPanel>(Assert.Single(strip.Panel.Children)).Children.Count);
    }

    [Fact]
    public void A_long_deck_builds_no_tile_until_its_slot_is_realized()
    {
        var deck = new Presentation();
        var factory = new SlideFactory();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        for (var i = 0; i < 300; i++) deck.AddExisting(factory.Create(deck.NextId(), deck.Master, SlideLayout.Blank));
        var actions = new DeckActions(deck, new UndoStack(), factory, new FakeTextCatalog());
        var built = 0;
        var strip = new SlideSorterStrip(new Thickness(0), _ =>
        {
            built++;
            return new Border();
        }, new DeckSectionHeaders(actions, new FakeTextCatalog(), PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact), new SlideStripLayout(), deck), new SlideStripLayout(), () => 120);

        strip.Update(deck, deck.Slides[0]);
        Assert.Equal(0, built);
        Assert.Equal(300, strip.Frames.Count);
        Assert.All(strip.Frames, frame => Assert.Equal(120, frame.Width));

        var slot = Assert.IsType<PulseOffice.UI.Controls.Panels.ViewportLazySlot>(strip.Frames[7]);
        slot.Realize();
        slot.Realize();
        Assert.Equal(1, built);
        Assert.IsType<Border>(slot.Child);
    }
}
