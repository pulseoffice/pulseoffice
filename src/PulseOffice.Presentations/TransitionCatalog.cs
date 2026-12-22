namespace PulseOffice.Presentations;

public enum TransitionGroup
{
    Subtle,
    Exciting,
    Dynamic,
}

public sealed record TransitionCatalogEntry(TransitionKind Kind, TransitionGroup Group, IReadOnlyList<TransitionDirection> Directions)
{
    public TransitionDirection DefaultDirection => Directions.Count > 0 ? Directions[0] : TransitionDirection.None;
}

public interface ITransitionCatalog
{
    IReadOnlyList<TransitionCatalogEntry> Entries { get; }

    TransitionCatalogEntry Find(TransitionKind kind);

    SlideTransition Choose(SlideTransition current, TransitionKind kind);

    IReadOnlyList<string> SoundsIn(Presentation deck);
}

public sealed class TransitionCatalog(ITransitionFamilies families) : ITransitionCatalog
{
    public TransitionCatalog() : this(new TransitionFamilies())
    {
    }

    public IReadOnlyList<TransitionCatalogEntry> Entries { get; } =
        [.. families.All.Select(family => new TransitionCatalogEntry(family.Kind, family.Group, family.Directions))];

    public TransitionCatalogEntry Find(TransitionKind kind) =>
        Entries.FirstOrDefault(entry => entry.Kind == kind) ?? new TransitionCatalogEntry(kind, TransitionGroup.Subtle, []);

    public SlideTransition Choose(SlideTransition current, TransitionKind kind)
    {
        ArgumentNullException.ThrowIfNull(current);
        var entry = Find(kind);
        var direction = entry.Directions.Contains(current.Direction) ? current.Direction : entry.DefaultDirection;
        return current with { Kind = kind, Direction = direction };
    }

    public IReadOnlyList<string> SoundsIn(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return [.. deck.Slides
            .Select(slide => slide.Transition.SoundPath)
            .OfType<string>()
            .Where(path => path.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase)];
    }
}
