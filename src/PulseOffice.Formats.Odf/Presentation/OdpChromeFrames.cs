using System.Xml.Linq;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;

namespace PulseOffice.Formats.Odf;

internal sealed class OdpChromeFrames(ISlideChromePlaces places, OdfUnits units, OdfValues values, OdfTextFrameWriter writer, OdfTextFrameReader reader)
{
    public OdpChromeFrames() : this(new SlideChromePlaces(), new OdfUnits(), new OdfValues(), new OdfTextFrameWriter(new OdfUnits(), new OdfTextAnchors()),
        new OdfTextFrameReader(new OdfValues(), new OdfTextAnchors()))
    {
    }

    private static readonly XNamespace Office = OdfPackage.Namespaces.Office;
    private static readonly XNamespace Style = OdfPackage.Namespaces.Style;
    private static readonly XNamespace Draw = OdfPackage.Namespaces.Draw;
    private static readonly XNamespace Fo = OdfPackage.Namespaces.Fo;
    private static readonly XNamespace Text = OdfPackage.Namespaces.Text;
    private static readonly XNamespace Presentation = OdfPackage.Namespaces.Presentation;

    private readonly AlignMirroring _aligns = new();
    private readonly OdpPlaceholderSlots _slots = new();
    private readonly OdfFontSizeBounds _sizes = new();
    private readonly OdfHeaderFooter _fields = new();

    public bool HasOwnPlaces(SlideMaster master, SlideLayoutTemplate layout, SlideSize size) =>
        places.Kinds.Any(kind => Differs(places.Of(master, layout, kind, size), places.OfMaster(master, kind, size)));

    public IEnumerable<XElement> Write(SlideMaster master, SlideLayoutTemplate? layout, SlideSize size, ICollection<XElement> automaticStyles, OdpWriteSession session)
    {
        foreach (var kind in places.Kinds.Where(kind => Shows(master.Elements, kind)))
            yield return Frame(kind, layout is null ? places.OfMaster(master, kind, size) : places.Of(master, layout, kind, size), automaticStyles, session, session.Deck.ThemeOfMaster(master).Fonts);
    }

    public SlideLayoutTemplate Read(XElement page, XElement styles, SlideMaster master, SlideLayoutTemplate layout, SlideSize size)
    {
        var own = Read(page, styles, size).Where(place => places.KindOf(place.Slot) is { } kind && Differs(place, places.Of(master, layout, kind, size))).ToList();
        return own.Count == 0 ? layout : layout with
        {
            Placeholders = [.. layout.Placeholders.Where(placeholder => own.All(place => places.KindOf(place.Slot) != places.KindOf(placeholder.Slot))), .. own],
        };
    }

    private bool Shows(MasterElements shown, ChromeKind kind) => kind switch
    {
        ChromeKind.Date => shown.Date,
        ChromeKind.Footer => shown.Footer,
        _ => shown.SlideNumber,
    };

    private bool Differs(PlaceholderTemplate a, PlaceholderTemplate b) => !places.Same(a, b);

    public IEnumerable<XElement> WriteOwn(Slide slide, HeaderFooterSettings settings, OdpWriteSession session)
    {
        var styles = new List<XElement>();
        foreach (var kind in Own(slide, settings, session.Deck.MasterOf(slide).Elements))
        {
            var frame = Frame(kind, places.Of(session.Deck.MasterOf(slide), slide, kind, session.Deck.Size), styles, session, session.Deck.ThemeOf(slide).Fonts);
            frame.SetAttributeValue(Draw + "layer", "layout");
            yield return frame;
        }
        foreach (var style in styles) session.AddStyle(style);
    }

    public IReadOnlyList<ChromeKind> Own(Slide slide, HeaderFooterSettings settings, MasterElements elements) =>
        !slide.ShowMasterObjects || slide.HeaderFooter is null && slide.Layout == SlideLayout.TitleSlide && !settings.ShowOnTitleSlide ? []
        : [.. places.Kinds.Where(kind => places.IsOwn(slide, kind) && Shows(elements, kind) && Shows(slide.HeaderFooter ?? settings, kind))];

    public void ReadOwn(XElement body, XElement content, Presentation deck)
    {
        var classes = places.Kinds.Select(kind => _slots.ClassOf(places.Standard(kind, deck.Size).Slot, PlaceholderRole.Text, empty: false)).ToHashSet(StringComparer.Ordinal);
        var styles = new Lazy<ChromeStyles>(() => StylesOf(content));
        foreach (var (page, slide) in body.Elements(Draw + "page").Zip(deck.Slides))
        {
            if (!page.Elements(Draw + "frame").Any(frame => classes.Contains((string?)frame.Attribute(Presentation + "class")))) continue;
            var master = deck.MasterOf(slide);
            slide.Chrome = [.. Read(page, styles.Value, deck.Size).Where(place => places.KindOf(place.Slot) is { } kind && Differs(place, places.Of(master, master.Template(slide), kind, deck.Size)))];
        }
    }

    private bool Shows(HeaderFooterSettings settings, ChromeKind kind) => kind switch
    {
        ChromeKind.Date => settings.ShowDate,
        ChromeKind.Footer => settings.ShowFooter,
        _ => settings.ShowSlideNumber,
    };

    private XElement Frame(ChromeKind kind, PlaceholderTemplate place, ICollection<XElement> automaticStyles, OdpWriteSession session, FontScheme fonts)
    {
        var seed = place.Seed;
        var frameStyle = session.NextStyle("Mch");
        var paragraphStyle = session.NextStyle("MP");
        var spanStyle = session.NextStyle("MT");
        automaticStyles.Add(Named(frameStyle, "presentation",
            new XElement(Style + "graphic-properties", new XAttribute(Draw + "fill", "none"), new XAttribute(Draw + "stroke", "none"), writer.Attributes(place.Frame, place.Bounds.Height))));
        automaticStyles.Add(Named(paragraphStyle, "paragraph",
            new XElement(Style + "paragraph-properties", new XAttribute(Fo + "text-align", units.Align(_aligns.Physical(seed.Align, seed.Direction))),
                seed.Direction is { } direction ? new XAttribute(Style + "writing-mode", direction == TextDirection.RightToLeft ? "rl-tb" : "lr-tb") : null)));
        automaticStyles.Add(Named(spanStyle, "text",
            new XElement(Style + "text-properties", new XAttribute(Fo + "font-size", units.Pt(seed.FontSize)),
                new XAttribute(Fo + "font-family", fonts.Minor),
                seed.Bold ? new XAttribute(Fo + "font-weight", "bold") : null,
                seed.Italic ? new XAttribute(Fo + "font-style", "italic") : null,
                seed.Color is { } color ? new XAttribute(Fo + "color", units.Hex(color)) : null,
                seed.Color is null && seed.ColorRole is { } role ? new XAttribute(SeedStyleBuilder.SeedRole, role.ToString()) : null)));

        var name = _slots.ClassOf(place.Slot, place.Role, empty: false)!;
        var paragraph = _fields.FieldFor(name);
        return new XElement(Draw + "frame",
            new XAttribute(Presentation + "style-name", frameStyle),
            new XAttribute(Draw + "layer", "backgroundobjects"),
            new XAttribute(Presentation + "placeholder", "true"),
            new XAttribute(Presentation + "class", name),
            units.Bounds(place.Bounds, OdfPackage.Namespaces.Svg),
            new XElement(Draw + "text-box",
                new XElement(Text + "p", new XAttribute(Text + "style-name", paragraphStyle),
                    new XElement(Text + "span", new XAttribute(Text + "style-name", spanStyle), paragraph.Nodes()))));
    }

    private XElement Named(string name, string family, XElement properties) =>
        new(Style + "style", new XAttribute(Style + "name", name), new XAttribute(Style + "family", family), properties);

    public IReadOnlyList<PlaceholderTemplate> Read(XElement page, XElement styles, SlideSize size) => Read(page, StylesOf(styles), size);

    private ChromeStyles StylesOf(XElement root) => new(
        new OdfTextFrameStylesBuilder(reader).Build(null, root),
        (root.Element(Office + "automatic-styles")?.Elements(Style + "style") ?? [])
            .GroupBy(style => ((string?)style.Attribute(Style + "family"), (string?)style.Attribute(Style + "name")))
            .ToDictionary(styles => styles.Key, styles => styles.First()));

    private IReadOnlyList<PlaceholderTemplate> Read(XElement page, ChromeStyles styles, SlideSize size)
    {
        var frames = page.Elements(Draw + "frame").ToList();
        return [.. places.Kinds
            .Select(kind => (Standard: places.Standard(kind, size), Frame: frames.FirstOrDefault(frame =>
                (string?)frame.Attribute(Presentation + "class") == _slots.ClassOf(places.Standard(kind, size).Slot, PlaceholderRole.Text, empty: false))))
            .Where(entry => entry.Frame is not null)
            .Select(entry => entry.Standard with
            {
                Bounds = values.Bounds(entry.Frame!),
                Frame = styles.Frames.Of(entry.Frame!).ToFrame(entry.Standard.Frame),
                Seed = Seed(entry.Frame!, styles.Automatic, entry.Standard.Seed),
            })
            .Where(place => place.Bounds is { Width.Value: > 0, Height.Value: > 0 })];
    }

    private TextParagraph Seed(XElement frame, IReadOnlyDictionary<(string?, string?), XElement> automatic, TextParagraph standard)
    {
        var paragraph = frame.Descendants(Text + "p").FirstOrDefault();
        XElement?[] layers =
        [
            Styled(automatic, "text", paragraph?.Descendants(Text + "span").LastOrDefault()?.Attribute(Text + "style-name")),
            Styled(automatic, "paragraph", paragraph?.Attribute(Text + "style-name")),
            Styled(automatic, "presentation", frame.Attribute(Presentation + "style-name")),
        ];
        string? Property(string group, XName name) =>
            layers.Select(layer => (string?)layer?.Element(Style + group)?.Attribute(name)).FirstOrDefault(value => value is not null);

        var direction = Property("paragraph-properties", Style + "writing-mode") switch
        {
            "rl-tb" or "rl" => TextDirection.RightToLeft,
            "lr-tb" or "lr" => TextDirection.LeftToRight,
            _ => standard.Direction,
        };
        var seed = standard with
        {
            Direction = direction,
            Align = Property("paragraph-properties", Fo + "text-align") is { } align ? _aligns.Physical(values.Align(align, _aligns.Physical(standard.Align, direction)), direction) : standard.Align,
            FontSize = Property("text-properties", Fo + "font-size") is { } size && !size.EndsWith('%') ? _sizes.Bounded(values.Points(size)) ?? standard.FontSize : standard.FontSize,
            Bold = Property("text-properties", Fo + "font-weight") == "bold",
            Italic = Property("text-properties", Fo + "font-style") == "italic",
        };
        if (Enum.TryParse<ColorRole>(Property("text-properties", SeedStyleBuilder.SeedRole), out var role) && Enum.IsDefined(role)) return seed with { ColorRole = role };
        return values.Color(Property("text-properties", Fo + "color")) is { } color ? seed with { Color = 0xFF000000u | color } : seed;
    }

    private XElement? Styled(IReadOnlyDictionary<(string?, string?), XElement> automatic, string family, XAttribute? name) =>
        name is null ? null : automatic.GetValueOrDefault((family, name.Value));

    private sealed record ChromeStyles(OdfTextFrameStyles Frames, IReadOnlyDictionary<(string?, string?), XElement> Automatic);
}
