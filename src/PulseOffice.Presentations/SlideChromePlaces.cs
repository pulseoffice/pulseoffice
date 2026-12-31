using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;

namespace PulseOffice.Presentations;

public enum ChromeKind { Date, Footer, Number }

public interface ISlideChromePlaces
{
    IReadOnlyList<ChromeKind> Kinds { get; }

    ChromeKind? KindOf(PlaceholderSlot? slot);

    PlaceholderTemplate Standard(ChromeKind kind, SlideSize size);

    PlaceholderTemplate OfMaster(SlideMaster master, ChromeKind kind, SlideSize size);

    PlaceholderTemplate Of(SlideMaster master, SlideLayoutTemplate layout, ChromeKind kind, SlideSize size);

    PlaceholderTemplate Of(SlideMaster master, Slide slide, ChromeKind kind, SlideSize size);

    bool IsOwn(Slide slide, ChromeKind kind);

    bool Same(PlaceholderTemplate first, PlaceholderTemplate second);

    IReadOnlyList<PlaceholderTemplate> With(IReadOnlyList<PlaceholderTemplate> placeholders, ChromeKind kind, PlaceholderTemplate? place);

    IReadOnlyList<PlaceholderTemplate> Mirrored(SlideMaster master, SlideSize size);
}

public sealed class SlideChromePlaces : ISlideChromePlaces
{
    private const double PointSize = 12;
    private const double ReferenceHeightPoints = 540;

    private readonly IReadOnlyDictionary<ChromeKind, StandardPlace> _standard = new Dictionary<ChromeKind, StandardPlace>
    {
        [ChromeKind.Date] = new("dt", 10, 0.035, 0.24, TextAlign.Left),
        [ChromeKind.Footer] = new("ftr", 11, 0.36, 0.28, TextAlign.Center),
        [ChromeKind.Number] = new("sldNum", 12, 0.725, 0.24, TextAlign.Right),
    };

    public IReadOnlyList<ChromeKind> Kinds { get; } = [ChromeKind.Date, ChromeKind.Footer, ChromeKind.Number];

    public ChromeKind? KindOf(PlaceholderSlot? slot) => slot?.Kind switch
    {
        "dt" => ChromeKind.Date,
        "ftr" => ChromeKind.Footer,
        "sldNum" => ChromeKind.Number,
        _ => null,
    };

    public PlaceholderTemplate Standard(ChromeKind kind, SlideSize size)
    {
        var place = _standard[kind];
        var bounds = new DocumentRect(Part(size.Width, place.Left), Part(size.Height, 0.93), Part(size.Width, place.Width), Part(size.Height, 0.05));
        var points = Math.Max(1, size.Height.ToPoints() * PointSize / ReferenceHeightPoints);
        return new PlaceholderTemplate(PlaceholderRole.Text, bounds, new TextParagraph(string.Empty) { FontSize = points, Align = place.Align })
        {
            Slot = new PlaceholderSlot(place.Slot, place.Index, "quarter"),
            Frame = TextFrame.Default with { Anchor = TextAnchor.Middle, Insets = new TextInsets(0, 0, 0, 0) },
        };
    }

    public PlaceholderTemplate OfMaster(SlideMaster master, ChromeKind kind, SlideSize size)
    {
        ArgumentNullException.ThrowIfNull(master);
        return Placed(master.Chrome, kind) ?? Standard(kind, size);
    }

    public PlaceholderTemplate Of(SlideMaster master, SlideLayoutTemplate layout, ChromeKind kind, SlideSize size)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return Placed(layout.Placeholders, kind) ?? OfMaster(master, kind, size);
    }

    public PlaceholderTemplate Of(SlideMaster master, Slide slide, ChromeKind kind, SlideSize size)
    {
        ArgumentNullException.ThrowIfNull(master);
        ArgumentNullException.ThrowIfNull(slide);
        return Placed(slide.Chrome, kind) ?? Of(master, master.Template(slide), kind, size);
    }

    public bool IsOwn(Slide slide, ChromeKind kind)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return Placed(slide.Chrome, kind) is not null;
    }

    public bool Same(PlaceholderTemplate first, PlaceholderTemplate second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return first.Seed.Align == second.Seed.Align && first.Seed.Direction == second.Seed.Direction && Math.Abs(first.Seed.FontSize - second.Seed.FontSize) <= PointTolerance
            && first.Seed.Bold == second.Seed.Bold && first.Seed.Italic == second.Seed.Italic && first.Seed.Color == second.Seed.Color && first.Seed.ColorRole == second.Seed.ColorRole
            && Near(first.Bounds.Left, second.Bounds.Left) && Near(first.Bounds.Top, second.Bounds.Top) && Near(first.Bounds.Width, second.Bounds.Width) && Near(first.Bounds.Height, second.Bounds.Height);
    }

    public IReadOnlyList<PlaceholderTemplate> With(IReadOnlyList<PlaceholderTemplate> placeholders, ChromeKind kind, PlaceholderTemplate? place)
    {
        ArgumentNullException.ThrowIfNull(placeholders);
        var others = placeholders.Where(placeholder => KindOf(placeholder.Slot) != kind);
        return place is null ? [.. others] : [.. others, place];
    }

    private const double PointTolerance = 0.05;
    private const int TwipTolerance = 2;

    private bool Near(Twip a, Twip b) => Math.Abs(a.Value - b.Value) <= TwipTolerance;

    public IReadOnlyList<PlaceholderTemplate> Mirrored(SlideMaster master, SlideSize size) =>
        [.. Kinds.Select(kind => Mirrored(OfMaster(master, kind, size), size))];

    private PlaceholderTemplate Mirrored(PlaceholderTemplate place, SlideSize size) => place with
    {
        Bounds = place.Bounds with { Left = new Twip(size.Width.Value - place.Bounds.Left.Value - place.Bounds.Width.Value) },
        Seed = place.Seed with { Direction = TextDirection.RightToLeft },
    };

    private PlaceholderTemplate? Placed(IReadOnlyList<PlaceholderTemplate> placeholders, ChromeKind kind) =>
        placeholders.FirstOrDefault(placeholder => KindOf(placeholder.Slot) == kind && placeholder.Bounds is { Width.Value: > 0, Height.Value: > 0 });

    private Twip Part(Twip whole, double share) => new((int)Math.Round(whole.Value * share));

    private sealed record StandardPlace(string Slot, uint Index, double Left, double Width, TextAlign Align);
}
