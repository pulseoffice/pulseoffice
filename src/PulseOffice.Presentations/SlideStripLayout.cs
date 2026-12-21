namespace PulseOffice.Presentations;

public sealed record SlideSectionHeader(string Name, Slide? StartSlide, EmptySection? Empty)
{
    public bool IsEmpty => Empty is not null;
}

public sealed record SlideStripItem(SlideSectionHeader? Header, Slide? Slide, int SlideIndex);

public sealed class SlideStripLayout
{
    private readonly HashSet<string> _folded = new(StringComparer.Ordinal);

    private Slide? _visited;

    public event EventHandler? FoldingChanged;

    public bool IsFolded(SlideSectionHeader header) =>
        header.StartSlide is { } start && _folded.Contains(start.Id);

    public bool CanFold(Presentation deck) => deck.Slides.Any(slide => slide.SectionName is not null);

    public void Toggle(SlideSectionHeader header)
    {
        if (header.StartSlide is not { } start) return;
        if (!_folded.Remove(start.Id)) _folded.Add(start.Id);
        FoldingChanged?.Invoke(this, EventArgs.Empty);
    }

    public void FoldAll(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        _folded.UnionWith(deck.Slides.Where(slide => slide.SectionName is not null).Select(slide => slide.Id));
        FoldingChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UnfoldAll()
    {
        _folded.Clear();
        FoldingChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<SlideStripItem> Items(Presentation deck, Slide? current)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var items = new List<SlideStripItem>();
        var ids = deck.Slides.Select(slide => slide.Id).ToHashSet(StringComparer.Ordinal);
        _folded.IntersectWith(deck.Slides.Where(slide => slide.SectionName is not null).Select(slide => slide.Id));
        var folded = new HashSet<Slide>(ReferenceEqualityComparer.Instance);
        Slide? sectionStart = null;
        foreach (var slide in deck.Slides)
        {
            if (slide.SectionName is not null) sectionStart = slide;
            if (sectionStart is not null && _folded.Contains(sectionStart.Id)) folded.Add(slide);
        }
        if (current is not null && !ReferenceEquals(current, _visited) && folded.Contains(current)) UnfoldSectionOf(deck, current, folded);
        _visited = current ?? _visited;
        for (var index = 0; index < deck.Slides.Count; index++)
        {
            var slide = deck.Slides[index];
            foreach (var empty in deck.EmptySections.Where(section => section.BeforeSlideId == slide.Id))
                items.Add(new SlideStripItem(new SlideSectionHeader(empty.Name, null, empty), null, -1));
            if (slide.SectionName is { } name)
                items.Add(new SlideStripItem(new SlideSectionHeader(name, slide, null), null, -1));
            if (!folded.Contains(slide)) items.Add(new SlideStripItem(null, slide, index));
        }
        foreach (var empty in deck.EmptySections.Where(section => section.BeforeSlideId is null || !ids.Contains(section.BeforeSlideId)))
            items.Add(new SlideStripItem(new SlideSectionHeader(empty.Name, null, empty), null, -1));
        return items;
    }

    private void UnfoldSectionOf(Presentation deck, Slide current, HashSet<Slide> folded)
    {
        var index = deck.IndexOf(current);
        var start = index;
        while (start > 0 && deck.Slides[start].SectionName is null) start--;
        _folded.Remove(deck.Slides[start].Id);
        for (var at = start; at < deck.Slides.Count && (at == start || deck.Slides[at].SectionName is null); at++)
            folded.Remove(deck.Slides[at]);
    }
}
