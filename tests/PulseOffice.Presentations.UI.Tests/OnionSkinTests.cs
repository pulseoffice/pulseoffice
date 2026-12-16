using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class OnionSkinTests
{
    [Fact]
    public void The_skin_is_the_slide_before_and_the_first_slide_has_none()
    {
        var deck = new Presentation();
        var first = new Slide("a", SlideLayout.Blank);
        var second = new Slide("b", SlideLayout.Blank);
        deck.AddExisting(first);
        deck.AddExisting(second);
        var source = new OnionSkinSource();

        Assert.Same(first, source.Under(deck, second));
        Assert.Null(source.Under(deck, first));
        Assert.Null(source.Under(deck, null));
    }

    [Fact]
    public void The_toggle_is_a_view_option_that_starts_off()
    {
        var options = new DeckViewOptions();
        var changes = 0;
        options.Changed += (_, _) => changes++;

        Assert.False(options.OnionSkin);
        options.ToggleOnionSkin();

        Assert.True(options.OnionSkin);
        Assert.Equal(1, changes);
    }
}
