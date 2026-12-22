using System.Runtime.CompilerServices;

namespace PulseOffice.Presentations.UI;

public interface IDeckPosterFill
{
    Task FillAsync(Presentation deck);
}

public sealed class DeckPosterFill(IMediaFirstLook looks) : IDeckPosterFill
{
    private readonly ConditionalWeakTable<Presentation, object> _filled = [];

    public async Task FillAsync(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (!_filled.TryAdd(deck, new object())) return;
        var waiting = deck.Slides.SelectMany(slide => slide.Elements.OfType<MediaElement>()
            .Where(media => media.Kind == MediaKind.Video && media.PosterData is not { Length: > 0 })
            .Select(media => (slide, media))).ToList();
        foreach (var (slide, media) in waiting)
        {
            if (await looks.LookAsync(media, deck).ConfigureAwait(true) is not { Poster: { Length: > 0 } poster }) continue;
            if (slide.Find(media.Id) is not MediaElement current || current.PosterData is { Length: > 0 } || !ReferenceEquals(current.Data, media.Data)) continue;
            slide.Replace(current with { PosterData = poster });
            deck.Raise();
        }
    }
}
