namespace PulseOffice.Presentations;

public sealed record SectionArrangement(IReadOnlyList<Slide> Slides, IReadOnlyList<EmptySection> EmptySections);

public interface ISectionReordering
{
    int IndexOf(Presentation deck, string name, string? id, Slide? start);

    bool CanMove(Presentation deck, int section, int offset);

    SectionArrangement? Moved(Presentation deck, int section, int offset);
}

public sealed class SectionReordering(ISlideSections sections) : ISectionReordering
{
    public SectionReordering() : this(new SlideSections())
    {
    }

    public int IndexOf(Presentation deck, string name, string? id, Slide? start)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var ordered = sections.Ordered(deck);
        for (var index = 0; index < ordered.Count; index++)
        {
            var section = ordered[index];
            if (start is not null ? section.Slides.Count > 0 && ReferenceEquals(section.Slides[0], start)
                : section.Slides.Count == 0 && string.Equals(section.Name, name, StringComparison.Ordinal) && string.Equals(section.Id, id, StringComparison.Ordinal))
                return index;
        }
        return -1;
    }

    public bool CanMove(Presentation deck, int section, int offset)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var count = sections.Ordered(deck).Count;
        return section >= 0 && section < count && section + offset >= 0 && section + offset < count && offset != 0;
    }

    public SectionArrangement? Moved(Presentation deck, int section, int offset)
    {
        if (!CanMove(deck, section, offset)) return null;
        var blocks = sections.Ordered(deck).ToList();
        var moving = blocks[section];
        blocks.RemoveAt(section);
        blocks.Insert(section + offset, moving);

        var sectioned = blocks.SelectMany(block => block.Slides).ToHashSet();
        var slides = deck.Slides.Where(slide => !sectioned.Contains(slide)).Concat(blocks.SelectMany(block => block.Slides)).ToList();
        var empties = new List<EmptySection>();
        for (var index = 0; index < blocks.Count; index++)
        {
            if (blocks[index].Slides.Count > 0) continue;
            var next = blocks.Skip(index + 1).FirstOrDefault(block => block.Slides.Count > 0);
            var existing = deck.EmptySections.FirstOrDefault(empty => string.Equals(empty.Name, blocks[index].Name, StringComparison.Ordinal) && string.Equals(empty.Id, blocks[index].Id, StringComparison.Ordinal) && !empties.Contains(empty));
            var anchored = new EmptySection(blocks[index].Name, blocks[index].Id, next?.Slides[0].Id);
            empties.Add(existing is not null && existing.BeforeSlideId == anchored.BeforeSlideId ? existing : anchored);
        }
        return new SectionArrangement(slides, empties);
    }
}
