namespace PulseOffice.Presentations;

public sealed record DeckSection(string Name, IReadOnlyList<Slide> Slides);

public sealed record SectionMarker(string Name, string? Id);

public sealed record EmptySection(string Name, string? Id, string? BeforeSlideId);

public sealed record OrderedSection(string Name, string? Id, IReadOnlyList<Slide> Slides);

public interface ISlideSections
{
    IReadOnlyList<OrderedSection> Ordered(Presentation deck);

    Slide? StartOf(IReadOnlyList<Slide> slides, Slide slide);
}

public sealed class SlideSections : ISlideSections
{
    public IReadOnlyList<DeckSection> Group(IReadOnlyList<Slide> slides)
    {
        ArgumentNullException.ThrowIfNull(slides);

        var sections = new List<DeckSection>();
        List<Slide>? current = null;

        foreach (var slide in slides)
        {
            if (slide.SectionName is { } name)
            {
                current = [];
                sections.Add(new DeckSection(name, current));
            }

            current?.Add(slide);
        }

        return sections;
    }

    public IReadOnlyList<OrderedSection> Ordered(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var sections = new List<OrderedSection>();
        List<Slide>? current = null;
        foreach (var slide in deck.Slides)
        {
            foreach (var empty in deck.EmptySections.Where(section => section.BeforeSlideId == slide.Id))
                sections.Add(new OrderedSection(empty.Name, empty.Id, []));
            if (slide.SectionName is { } name)
            {
                current = [];
                sections.Add(new OrderedSection(name, slide.SectionId, current));
            }
            current?.Add(slide);
        }
        var ids = deck.Slides.Select(slide => slide.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var empty in deck.EmptySections.Where(section => section.BeforeSlideId is null || !ids.Contains(section.BeforeSlideId)))
            sections.Add(new OrderedSection(empty.Name, empty.Id, []));
        return sections;
    }

    public EmptySection? EmptyNear(Presentation deck, Slide slide)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(slide);
        var index = deck.Slides.Select((each, position) => (Slide: each, Position: position)).FirstOrDefault(pair => ReferenceEquals(pair.Slide, slide), (Slide: slide, Position: -1)).Position;
        if (index < 0) return null;
        var nextId = index + 1 < deck.Slides.Count ? deck.Slides[index + 1].Id : null;
        var ids = deck.Slides.Select(each => each.Id).ToHashSet(StringComparer.Ordinal);
        bool After(EmptySection section) => nextId is null
            ? section.BeforeSlideId is null || !ids.Contains(section.BeforeSlideId)
            : section.BeforeSlideId == nextId;
        return deck.EmptySections.FirstOrDefault(After)
            ?? deck.EmptySections.LastOrDefault(section => section.BeforeSlideId == slide.Id);
    }

    public Slide? StartOf(IReadOnlyList<Slide> slides, Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slides);
        ArgumentNullException.ThrowIfNull(slide);

        var index = -1;
        for (var i = 0; i < slides.Count; i++)
            if (ReferenceEquals(slides[i], slide)) { index = i; break; }

        if (index < 0) return null;

        for (var i = index; i >= 0; i--)
            if (slides[i].SectionName is not null) return slides[i];

        return null;
    }

    public IReadOnlyList<string?> MarkersAfterMove(IReadOnlyList<Slide> slides, int from, int to) =>
        [.. SectionsAfterMove(slides, from, to).Select(marker => marker?.Name)];

    public IReadOnlyList<SectionMarker?> SectionsAfterMove(IReadOnlyList<Slide> slides, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(slides);
        var markers = slides.Select(slide => slide.SectionName is { } name ? new SectionMarker(name, slide.SectionId) : null).ToList();
        if (from < 0 || from >= markers.Count) return markers;

        var moved = markers[from];
        markers.RemoveAt(from);
        if (moved is not null && from < markers.Count && markers[from] is null) markers[from] = moved;

        var target = Math.Clamp(to, 0, markers.Count);
        markers.Insert(target, null);
        if (target == 0 && markers.Count > 1 && markers[1] is { } first)
        {
            markers[0] = first;
            markers[1] = null;
        }

        return markers;
    }
}
