using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed class PptxHeaderFooter(IHeaderFooterDateFormats formats, PulseOffice.Text.Rich.ITextCultures cultures, ISlideChromePlaces places, OoxmlWriteUnits units)
{
    public PptxHeaderFooter()
        : this(new HeaderFooterDateFormats(), new PulseOffice.Text.Rich.TextCultures(), new SlideChromePlaces(), new OoxmlWriteUnits(new SchemeRoles()))
    {
    }

    private readonly IHeaderFooterDateFormats _formats = formats;

    public IEnumerable<P.Shape> Shapes(HeaderFooterSettings settings, Slide slide, int number, SlideSize size, uint firstId, SlideMaster master, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(master);
        var shown = master.Elements;
        var layout = master.Template(slide);
        PlaceholderTemplate? Own(ChromeKind kind) => places.IsOwn(slide, kind) ? places.Of(master, slide, kind, size) : null;
        if (!settings.Any || !slide.ShowMasterObjects) yield break;
        if (slide.Layout == SlideLayout.TitleSlide && !settings.ShowOnTitleSlide) yield break;

        var id = firstId;

        if (settings.ShowDate && shown.Date)
            yield return Shape(id++, "Date Placeholder", P.PlaceholderValues.DateAndTime, Index(layout, "dt", 10), Own(ChromeKind.Date), settings.DateIsFixed
                ? Run(settings.FixedDate)
                : Field(_formats.For(settings.DateFormat).PptxType,
                    _formats.Render(settings.DateFormat, DateTime.Now, cultures.For(language))));

        if (settings.ShowFooter && shown.Footer)
            yield return Shape(id++, "Footer Placeholder", P.PlaceholderValues.Footer, Index(layout, "ftr", 11), Own(ChromeKind.Footer), Run(settings.FooterText));

        if (settings.ShowSlideNumber && shown.SlideNumber)
            yield return Shape(id, "Slide Number Placeholder", P.PlaceholderValues.SlideNumber, Index(layout, "sldNum", 12), Own(ChromeKind.Number),
                Field("slidenum", number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    private uint Index(SlideLayoutTemplate layout, string kind, uint standard) =>
        layout.Placeholders.Select(placeholder => placeholder.Slot).FirstOrDefault(slot => slot?.Kind == kind)?.Index ?? standard;

    public HeaderFooterSettings? Read(IEnumerable<SlidePart> slides)
    {
        var parts = slides.ToList();
        var placeholders = parts
            .SelectMany(part => part.Slide?.CommonSlideData?.ShapeTree?.Elements<P.Shape>() ?? [])
            .Select(shape => (Shape: shape, Type: shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.GetFirstChild<P.PlaceholderShape>()?.Type?.Value))
            .Where(item => item.Type is not null)
            .ToList();

        var date = placeholders.FirstOrDefault(item => item.Type == P.PlaceholderValues.DateAndTime).Shape;
        var footer = placeholders.FirstOrDefault(item => item.Type == P.PlaceholderValues.Footer).Shape;
        var number = placeholders.Any(item => item.Type == P.PlaceholderValues.SlideNumber);
        var dateField = date?.Descendants<D.Field>().FirstOrDefault();
        var fixedDate = date is not null && dateField is null;

        var settings = new HeaderFooterSettings
        {
            ShowDate = date is not null,
            DateIsFixed = fixedDate,
            FixedDate = fixedDate ? date!.InnerText : string.Empty,
            DateFormat = _formats.FromPptxType(dateField?.Type?.Value) ?? HeaderFooterDateFormat.ShortDate,
            ShowFooter = footer is not null,
            FooterText = footer?.InnerText ?? string.Empty,
            ShowSlideNumber = number,
            ShowOnTitleSlide = ShownOnTitleSlides(parts),
        };
        return settings.Any ? settings : null;
    }

    private bool ShownOnTitleSlides(IReadOnlyList<SlidePart> parts)
    {
        var titles = parts.Where(IsTitleSlide).ToList();
        if (titles.Count == 0) return true;
        if (titles.Count == parts.Count) return true;
        return titles.Any(HasChrome);
    }

    private bool IsTitleSlide(SlidePart part) =>
        part.SlideLayoutPart?.SlideLayout?.Type?.Value == P.SlideLayoutValues.Title;

    private bool HasChrome(SlidePart part) =>
        (part.Slide?.CommonSlideData?.ShapeTree?.Elements<P.Shape>() ?? [])
            .Select(shape => shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.GetFirstChild<P.PlaceholderShape>()?.Type?.Value)
            .Any(type => type == P.PlaceholderValues.DateAndTime || type == P.PlaceholderValues.Footer || type == P.PlaceholderValues.SlideNumber);

    private P.Shape Shape(uint id, string name, P.PlaceholderValues type, uint index, PlaceholderTemplate? place, D.Paragraph paragraph) =>
        new(new P.NonVisualShapeProperties(
                new P.NonVisualDrawingProperties { Id = id, Name = name },
                new P.NonVisualShapeDrawingProperties(new D.ShapeLocks { NoGrouping = true }),
                new P.ApplicationNonVisualDrawingProperties(new P.PlaceholderShape { Type = type, Size = P.PlaceholderSizeValues.Quarter, Index = index })),
            place is null ? new P.ShapeProperties() : new P.ShapeProperties(units.Transform(place.Bounds)),
            new P.TextBody(new D.BodyProperties(), new D.ListStyle(), place is null ? paragraph : Aligned(paragraph, place.Seed)));

    private readonly PulseOffice.Text.Rich.Bidi.AlignMirroring _aligns = new();

    private readonly SchemeRoles _schemes = new();

    private readonly OoxmlValues _values = new();

    public IReadOnlyList<PlaceholderTemplate> ReadPlaces(SlidePart part, SlideMaster master, Slide slide, SlideSize size)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(master);
        ArgumentNullException.ThrowIfNull(slide);
        var own = new List<PlaceholderTemplate>();
        foreach (var shape in part.Slide?.CommonSlideData?.ShapeTree?.Elements<P.Shape>() ?? [])
        {
            var slot = shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.GetFirstChild<P.PlaceholderShape>();
            if (slot?.Type?.InnerText is not { } type || places.KindOf(new PulseOffice.Text.Rich.PlaceholderSlot(type)) is not { } kind) continue;
            var inherited = places.Of(master, master.Template(slide), kind, size);
            var read = inherited with { Bounds = BoundsOf(shape) ?? inherited.Bounds, Seed = SeedOf(shape, inherited.Seed) };
            if (!places.Same(read, inherited) && own.All(place => places.KindOf(place.Slot) != kind)) own.Add(read);
        }
        return own;
    }

    private PulseOffice.Foundation.Units.DocumentRect? BoundsOf(P.Shape shape) =>
        shape.ShapeProperties?.Transform2D is { Offset: { X.Value: var x, Y.Value: var y }, Extents: { Cx.Value: > 0 and var width, Cy.Value: > 0 and var height } }
            ? new PulseOffice.Foundation.Units.DocumentRect(_values.Twips(x), _values.Twips(y), _values.Twips(width), _values.Twips(height))
            : null;

    private PulseOffice.Text.Rich.TextParagraph SeedOf(P.Shape shape, PulseOffice.Text.Rich.TextParagraph inherited)
    {
        var paragraph = shape.TextBody?.Elements<D.Paragraph>().FirstOrDefault();
        var run = paragraph?.Descendants<D.RunProperties>().FirstOrDefault();
        var direction = paragraph?.ParagraphProperties?.RightToLeft?.Value switch
        {
            true => PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft,
            false when inherited.Direction is not null => PulseOffice.Text.Rich.Bidi.TextDirection.LeftToRight,
            _ => inherited.Direction,
        };
        var fill = run?.GetFirstChild<D.SolidFill>();
        var role = _schemes.Of(fill?.SchemeColor?.Val?.Value) is { } known and not PulseOffice.Text.Rich.ColorRole.Text ? known : (PulseOffice.Text.Rich.ColorRole?)null;
        var colour = fill?.RgbColorModelHex?.Val?.Value is { } hex ? _values.Color(hex) : (uint?)null;
        return inherited with
        {
            Direction = direction,
            Align = paragraph?.ParagraphProperties?.Alignment?.Value is { } align ? _aligns.Physical(_values.Align(align), direction) : inherited.Align,
            FontSize = run?.FontSize?.Value is { } size and > 0 ? size / 100.0 : inherited.FontSize,
            Bold = run?.Bold?.Value ?? inherited.Bold,
            Italic = run?.Italic?.Value ?? inherited.Italic,
            Color = role is not null ? null : colour ?? inherited.Color,
            ColorRole = role ?? (colour is null ? inherited.ColorRole : null),
        };
    }

    private D.Paragraph Aligned(D.Paragraph paragraph, PulseOffice.Text.Rich.TextParagraph seed)
    {
        var properties = new D.ParagraphProperties { Alignment = units.Align(_aligns.Physical(seed.Align, seed.Direction)) };
        if (seed.Direction is { } direction) properties.RightToLeft = direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft;
        paragraph.PrependChild(properties);
        foreach (var run in paragraph.Descendants<D.RunProperties>())
        {
            run.FontSize = (int)Math.Round(seed.FontSize * 100);
            run.Bold = seed.Bold;
            run.Italic = seed.Italic;
            if (seed.ColorRole is { } role) run.Append(new D.SolidFill(new D.SchemeColor { Val = _schemes.SchemeOf(role) }));
            else if (seed.Color is { } color) run.Append(new D.SolidFill(new D.RgbColorModelHex { Val = units.Hex(color) }));
        }
        return paragraph;
    }

    private D.Paragraph Run(string text) =>
        new(new D.Run(new D.RunProperties(), new D.Text(text)));

    private D.Paragraph Field(string type, string text) =>
        new(new D.Field(new D.RunProperties(), new D.Text(text)) { Id = "{" + Guid.NewGuid().ToString().ToUpperInvariant() + "}", Type = type });
}
