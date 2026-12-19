using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed class OnionSkinSource
{
    public Slide? Under(Presentation deck, Slide? current)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (current is null) return null;
        if (deck.Setup.CustomShowName is { } name
            && deck.CustomShows.FirstOrDefault(show => show.Name == name) is { } show
            && show.SlideIds.ToList().IndexOf(current.Id) is > 0 and var position)
            return deck.Slides.FirstOrDefault(slide => slide.Id == show.SlideIds[position - 1]);
        var index = deck.IndexOf(current);
        for (var before = index - 1; before >= 0; before--)
            if (!deck.Slides[before].Hidden) return deck.Slides[before];
        return null;
    }
}
