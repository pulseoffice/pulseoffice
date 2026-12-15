using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed class DeckCurrentSlideKeeper
{
    private int _index;

    public Slide? Keep(Presentation deck, Slide? current)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (deck.Slides.Count == 0) return Remember(deck, null);
        if (current is not null && deck.IndexOf(current) >= 0) return Remember(deck, current);
        var same = current is null ? null : deck.Slides.FirstOrDefault(slide => slide.Id == current.Id);
        return Remember(deck, same ?? deck.Slides[Math.Clamp(_index, 0, deck.Slides.Count - 1)]);
    }

    private Slide? Remember(Presentation deck, Slide? slide)
    {
        _index = slide is null ? 0 : deck.IndexOf(slide);
        return slide;
    }
}
