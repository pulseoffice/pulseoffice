using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed class OnionSkinSource
{
    public Slide? Under(Presentation deck, Slide? current)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (current is null) return null;
        var index = deck.IndexOf(current);
        return index > 0 ? deck.Slides[index - 1] : null;
    }
}
