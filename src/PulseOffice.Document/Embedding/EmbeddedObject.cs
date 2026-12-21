using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Document.Embedding;

public enum EmbeddedObjectKind
{
    Chart,
    Image,
    Shape,
    ShapeGroup,
    Table,
    SheetRange,
    TextFrame,
    Formula,
    Media,
    FormControl,
    Slicer,
}

public abstract record EmbeddedObject
{
    public required string Id { get; init; }
    public abstract EmbeddedObjectKind Kind { get; }

    public string? Name { get; init; }

    public string? Title { get; init; }
    public string? Description { get; init; }

    public DocumentSize NaturalSize { get; init; } = new(Twip.FromCentimeters(12), Twip.FromCentimeters(8));

    public SheetRangeLink? RangeLink { get; init; }

    public bool? AspectLock { get; init; }

    public bool LocksAspectRatio => AspectLock ?? LocksAspectByDefault;

    protected virtual bool LocksAspectByDefault => false;

    public EmbeddedObject WithAspectLock(bool locked) =>
        locked == LocksAspectRatio ? this : this with { AspectLock = locked };

    public abstract IReadOnlyCollection<ModuleKind> EditableIn { get; }
}
