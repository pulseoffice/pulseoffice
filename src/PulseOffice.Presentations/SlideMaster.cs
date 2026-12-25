using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public sealed record PlaceholderTemplate(PlaceholderRole Role, DocumentRect Bounds, TextParagraph Seed)
{
    public TextFrame Frame { get; init; } = TextFrame.Default;

    public PlaceholderSlot? Slot { get; init; }

    public bool IsChrome => Slot?.IsChrome == true;

    public bool IsFollowedBy(SlideElement element) =>
        element is not null && element.Bounds == Bounds && element.RotationDegrees == 0;
}

public sealed record SlideLayoutTemplate
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required SlideLayout Kind { get; init; }

    public ColorRole? Background { get; init; }

    public IReadOnlyList<PlaceholderTemplate> Placeholders { get; init; } = [];

    public IReadOnlyList<SlideElement> Objects { get; init; } = [];

    public bool HideMasterObjects { get; init; }

    public bool Stock { get; init; }

    public PlaceholderSlot SlotAt(int index)
    {
        var placeholder = Placeholders[index];
        var derived = Derived(placeholder.Role, index);
        return placeholder.Slot is not { } slot
            ? derived
            : slot with { Index = slot.Index ?? (slot.Kind is "title" or "ctrTitle" ? null : derived.Index) };
    }

    public PlaceholderSlot? SlotFor(PlaceholderRole role, int occurrence) =>
        IndexFor(role, occurrence) is { } index ? SlotAt(index) : null;

    public PlaceholderTemplate? PlaceholderFor(PlaceholderRole role, int occurrence) =>
        IndexFor(role, occurrence) is { } index ? Placeholders[index] : null;

    private int? IndexFor(PlaceholderRole role, int occurrence)
    {
        var matches = Placeholders.Select((placeholder, index) => (placeholder, index))
            .Where(pair => !pair.placeholder.IsChrome && pair.placeholder.Role == role)
            .ToList();
        return occurrence >= 0 && occurrence < matches.Count ? matches[occurrence].index : null;
    }

    private PlaceholderSlot Derived(PlaceholderRole role, int index) => role switch
    {
        PlaceholderRole.Title => new PlaceholderSlot(Kind == SlideLayout.TitleSlide ? "ctrTitle" : "title") { Vertical = IsVertical(index) },
        PlaceholderRole.Subtitle => new PlaceholderSlot("subTitle", Ordinal(index)),
        PlaceholderRole.Picture => new PlaceholderSlot("pic", Ordinal(index)),
        _ => new PlaceholderSlot("body", Ordinal(index)) { Vertical = IsVertical(index) },
    };

    private bool IsVertical(int index) => Placeholders[index].Frame.Layout.IsVertical;

    private uint Ordinal(int index) =>
        (uint)Placeholders.Take(index + 1).Count(placeholder => placeholder.Role != PlaceholderRole.Title && !placeholder.IsChrome);

    public bool HasOwnName =>
        Name.Trim().Length > 0
        && !string.Equals(Name, Kind.ToString(), StringComparison.OrdinalIgnoreCase)
        && !string.Equals(Name, StandardLayoutNames.Of(Kind), StringComparison.OrdinalIgnoreCase)
        && !(Kind == SlideLayout.TitleSlide && string.Equals(Name, "title", StringComparison.Ordinal));
}

public static class StandardLayoutNames
{
    private static readonly Dictionary<SlideLayout, string> Names = new()
    {
        [SlideLayout.TitleSlide] = "Title Slide",
        [SlideLayout.TitleAndContent] = "Title and Content",
        [SlideLayout.SectionHeader] = "Section Header",
        [SlideLayout.TwoContent] = "Two Content",
        [SlideLayout.Comparison] = "Comparison",
        [SlideLayout.TitleOnly] = "Title Only",
        [SlideLayout.Blank] = "Blank",
        [SlideLayout.ContentWithCaption] = "Content with Caption",
        [SlideLayout.PictureWithCaption] = "Picture with Caption",
        [SlideLayout.VerticalText] = "Title and Vertical Text",
        [SlideLayout.VerticalTitleAndText] = "Vertical Title and Text",
        [SlideLayout.CenteredText] = "Centered Text",
        [SlideLayout.ContentAndTwoContent] = "Content and Two Content",
        [SlideLayout.TwoContentAndContent] = "Two Content and Content",
        [SlideLayout.ContentOverContent] = "Content over Content",
        [SlideLayout.TwoContentOverContent] = "Two Content over Content",
        [SlideLayout.FourContent] = "Four Content",
        [SlideLayout.SixContent] = "Six Content",
        [SlideLayout.VerticalTitleTextChart] = "Vertical Title, Text and Chart",
        [SlideLayout.TitleTwoVerticalText] = "Title and Two Vertical Text",
    };

    public static string Of(SlideLayout kind) => Names.TryGetValue(kind, out var name) ? name : kind.ToString();
}

public sealed record MasterElements(bool Date = true, bool Footer = true, bool SlideNumber = true)
{
    public static readonly MasterElements All = new();
}

public sealed record SlideMaster
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required Theme Theme { get; init; }

    public ColorRole Background { get; init; } = ColorRole.Background;

    public uint? BackgroundColor { get; init; }

    public PulseOffice.Drawing.Assets.RasterImageObject? BackgroundImage { get; init; }

    public PulseOffice.Drawing.Shapes.ShapeFill? BackgroundFill { get; init; }

    public BackgroundImageLayout BackgroundLayout { get; init; } = BackgroundImageLayout.Stretched;

    public uint BackgroundOf(Theme theme, SlideLayout kind) => BackgroundOf(theme, Template(kind));

    public uint BackgroundOf(Theme theme, Slide slide) => BackgroundOf(theme, Template(slide));

    private uint BackgroundOf(Theme theme, SlideLayoutTemplate layout) =>
        layout.Background is { } role ? theme.Colors.Resolve(role) : BackgroundColor ?? theme.Colors.Resolve(Background);

    public IReadOnlyList<SlideLayoutTemplate> Layouts { get; init; } = [];

    public MasterElements Elements { get; init; } = MasterElements.All;

    public IReadOnlyList<PlaceholderTemplate> Chrome { get; init; } = [];

    public IReadOnlyList<SlideElement> Objects { get; init; } = [];

    public IEnumerable<SlideElement> DecorationFor(SlideLayout kind) => DecorationOf(Template(kind));

    public IEnumerable<SlideElement> DecorationFor(Slide slide) => DecorationOf(Template(slide));

    private IEnumerable<SlideElement> DecorationOf(SlideLayoutTemplate layout) =>
        layout.HideMasterObjects ? layout.Objects : Objects.Concat(layout.Objects);

    public SlideLayoutTemplate Template(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return Template(slide.Layout, slide.LayoutId);
    }

    public SlideLayoutTemplate Template(SlideLayout kind, string? layoutId) =>
        layoutId is not null && Layouts.FirstOrDefault(l => l.Kind == kind && string.Equals(l.Id, layoutId, StringComparison.Ordinal)) is { } exact
            ? exact
            : Template(kind);

    public SlideLayoutTemplate Template(SlideLayout kind) =>
        Layouts.FirstOrDefault(l => l.Kind == kind)
            ?? Layouts.FirstOrDefault(l => l.Kind == SlideLayout.Blank)
            ?? new SlideLayoutTemplate { Id = "blank", Name = "Blank", Kind = SlideLayout.Blank };
}
