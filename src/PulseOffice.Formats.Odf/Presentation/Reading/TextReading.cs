using System.Xml.Linq;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf;

internal sealed class PlaceholderRoles(OdfFreeTextShape freeText)
{
    private static readonly XNamespace Presentation = OdfPackage.Namespaces.Presentation;

    public IReadOnlyList<PlaceholderRole> Assign(IReadOnlyList<XElement> frames) => [.. frames.Select(Assign)];

    public SlideLayout Infer(IReadOnlyList<PlaceholderRole> roles)
    {
        var bodies = roles.Count(r => r == PlaceholderRole.Body);
        if (bodies >= 2) return SlideLayout.TwoContent;
        if (bodies == 1) return SlideLayout.TitleAndContent;
        return roles.Any(role => role != PlaceholderRole.Free) ? SlideLayout.TitleSlide : SlideLayout.Blank;
    }

    private PlaceholderRole Assign(XElement frame) =>
        !freeText.Is(frame) && (string?)frame.Attribute(Presentation + "class") is { } declared ? FromClass(declared) : PlaceholderRole.Free;

    private PlaceholderRole FromClass(string value) => value switch
    {
        "title" => PlaceholderRole.Title,
        "subtitle" => PlaceholderRole.Subtitle,
        "outline" or "notes" or "vertical_outline" or "chart" or "table" or "object" => PlaceholderRole.Body,
        "vertical_title" => PlaceholderRole.Title,
        "graphic" => PlaceholderRole.Picture,
        _ => PlaceholderRole.Free,
    };
}

internal sealed class TextFrameReader(OdfInteractionMapper interactions, OdfFreeTextShape freeText, IOdfParagraphReader paragraphs) : OdpPageReader
{
    private readonly OdfTextBackdrops _backdrops = new(new OdfShapeStyleReader());

    private readonly OdpElementRotation _rotation = new();

    private readonly OdpPlaceholderSlots _slots = new();

    public IReadOnlyList<XElement> Frames(XElement page) =>
        [.. page.Elements()
            .Where(frame => (frame.Name == Draw + "frame" && (frame.Element(Draw + "text-box") is not null || EmptyPlaceholder(frame))) || freeText.Is(frame))
            .Where(frame => (string?)frame.Attribute(Presentation + "class") is not ("date-time" or "footer" or "page-number" or "header"))];

    private bool EmptyPlaceholder(XElement frame) =>
        (string?)frame.Attribute(Presentation + "placeholder") == "true"
        && _slots.IsEmptyObjectClass((string?)frame.Attribute(Presentation + "class"))
        && !frame.HasElements;

    private IReadOnlyList<TextParagraph> Paragraphs(XElement frame, PlaceholderRole role, OdpReadContext context)
    {
        if (role == PlaceholderRole.Free || frame.Element(Draw + "text-box") is not { HasElements: false })
            return paragraphs.Read(frame, context.Styles.Text, context.Styles.Presentation.Levels(frame));
        var seeded = new XElement(frame);
        var paragraph = new XElement(Text + "p");
        if ((string?)frame.Attribute(Draw + "text-style-name") is { Length: > 0 } style) paragraph.SetAttributeValue(Text + "style-name", style);
        seeded.Element(Draw + "text-box")!.Add(paragraph);
        return paragraphs.Read(seeded, context.Styles.Text, context.Styles.Presentation.Levels(seeded));
    }

    public override void Read(XElement page, SlideAssembly<string> assembly, OdpReadContext context)
    {
        var frames = Frames(page);

        for (var index = 0; index < frames.Count; index++)
        {
            var frame = frames[index];
            var role = assembly.Roles[index];
            var id = assembly.NextId(role.ToString().ToLowerInvariant());

            assembly.Remember((string?)frame.Attribute(XmlId) ?? (string?)frame.Attribute(Draw + "id"), id);
            assembly.Add(_rotation.Read(frame, new TextElement
            {
                Id = id,
                Bounds = context.Values.Bounds(frame),
                ZOrder = Position(frame),
                Text = new RichText(role, EmptyPlaceholder(frame) ? [] : Paragraphs(frame, role, context))
                {
                    Frame = context.Styles.Frames.Of(frame).ToFrame(TextFrame.Default),
                    Slot = role == PlaceholderRole.Free ? null : _slots.Read(frame, (string?)frame.Attribute(Presentation + "class")),
                },
                Backdrop = _backdrops.Read(frame, context.Styles.Drawings, context.Styles.Tables.FrameStyles) is { } backdrop
                    ? backdrop with { Outline = freeText.Outline(frame) }
                    : null,
                Name = (string?)frame.Attribute(Draw + "name") is { Length: > 0 } name ? name : null,
                Title = frame.Element(Svg + "title")?.Value is { Length: > 0 } title ? title : null,
                Description = frame.Element(Svg + "desc")?.Value is { Length: > 0 } description ? description : null,
            }));

            if (interactions.Read(frame, id) is { } action) assembly.Slide.AddInteraction(action);
        }
    }
}
