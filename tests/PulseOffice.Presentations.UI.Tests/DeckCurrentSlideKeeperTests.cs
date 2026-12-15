using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckCurrentSlideKeeperTests
{
    [Fact]
    public void A_removed_current_slide_gives_way_to_the_slide_at_its_place_not_the_first()
    {
        var deck = new Presentation();
        var slides = Enumerable.Range(0, 6).Select(index => new Slide($"s{index}", SlideLayout.Blank)).ToList();
        foreach (var slide in slides) deck.AddExisting(slide);
        var keeper = new DeckCurrentSlideKeeper();
        keeper.Keep(deck, slides[4]);

        deck.Remove(slides[4]);
        deck.Remove(slides[5]);

        Assert.Same(slides[3], keeper.Keep(deck, slides[4]));
    }

    [Fact]
    public void A_restored_copy_of_the_current_slide_is_found_by_its_id()
    {
        var deck = new Presentation();
        var first = new Slide("a", SlideLayout.Blank);
        var current = new Slide("b", SlideLayout.Blank);
        deck.AddExisting(first);
        var copy = new Slide("b", SlideLayout.Blank);
        deck.AddExisting(copy);

        Assert.Same(copy, new DeckCurrentSlideKeeper().Keep(deck, current));
    }
}
