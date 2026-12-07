using System.Globalization;
using DocumentFormat.OpenXml;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxVmlPlacement(VmlStyle styles, DocxObjectAlignments alignments)
{
    private const string WordNamespace = "urn:schemas-microsoft-com:office:word";

    private readonly IReadOnlyDictionary<string, HorizontalRelation> _horizontal = new Dictionary<string, HorizontalRelation>(StringComparer.OrdinalIgnoreCase)
    {
        ["text"] = HorizontalRelation.Paragraph,
        ["margin"] = HorizontalRelation.PageArea,
        ["page"] = HorizontalRelation.Page,
        ["char"] = HorizontalRelation.Character,
        ["left-margin-area"] = HorizontalRelation.Margin,
        ["right-margin-area"] = HorizontalRelation.EndMargin,
        ["inner-margin-area"] = HorizontalRelation.InsideMargin,
        ["outer-margin-area"] = HorizontalRelation.OutsideMargin,
    };

    private readonly IReadOnlyDictionary<string, VerticalRelation> _vertical = new Dictionary<string, VerticalRelation>(StringComparer.OrdinalIgnoreCase)
    {
        ["text"] = VerticalRelation.Paragraph,
        ["margin"] = VerticalRelation.PageArea,
        ["page"] = VerticalRelation.Page,
        ["line"] = VerticalRelation.Line,
        ["top-margin-area"] = VerticalRelation.Margin,
        ["bottom-margin-area"] = VerticalRelation.BottomMargin,
        ["inner-margin-area"] = VerticalRelation.InsideMargin,
        ["outer-margin-area"] = VerticalRelation.OutsideMargin,
    };

    public bool Absolute(IReadOnlyDictionary<string, string> style) =>
        style.TryGetValue("position", out var position) && position == "absolute";

    public ObjectAnchor Anchor(IReadOnlyDictionary<string, string> style, string paragraphId) =>
        Absolute(style) ? new CharacterAnchor(paragraphId) : new AsCharacterAnchor(paragraphId);

    public void Place(AnchoredObject item, OpenXmlElement shape, IReadOnlyDictionary<string, string> style, Twip shiftX, Twip shiftY)
    {
        if (!Absolute(style)) return;
        item.Placement = new ObjectPlacement(
            (styles.Length(style, "margin-left") ?? styles.Length(style, "left") ?? Twip.Zero) + shiftX,
            (styles.Length(style, "margin-top") ?? styles.Length(style, "top") ?? Twip.Zero) + shiftY)
        {
            Horizontal = style.TryGetValue("mso-position-horizontal-relative", out var horizontal) && _horizontal.TryGetValue(horizontal, out var across) ? across : HorizontalRelation.Paragraph,
            Vertical = style.TryGetValue("mso-position-vertical-relative", out var vertical) && _vertical.TryGetValue(vertical, out var down) ? down : VerticalRelation.Paragraph,
            HorizontalAlign = alignments.Horizontal(style.GetValueOrDefault("mso-position-horizontal")),
            VerticalAlign = alignments.Vertical(style.GetValueOrDefault("mso-position-vertical")),
        };
        var depth = style.TryGetValue("z-index", out var z) && int.TryParse(z, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) ? index : 0;
        item.InBackground = depth < 0;
        item.Wrap = Wrap(shape);
        item.WrapSpacing = new Margins(
            styles.Length(style, "mso-wrap-distance-left") ?? Twip.FromPoints(9),
            styles.Length(style, "mso-wrap-distance-top") ?? Twip.Zero,
            styles.Length(style, "mso-wrap-distance-right") ?? Twip.FromPoints(9),
            styles.Length(style, "mso-wrap-distance-bottom") ?? Twip.Zero);
    }

    private WrapMode Wrap(OpenXmlElement shape)
    {
        var wrap = shape.ChildElements.FirstOrDefault(child => child.LocalName == "wrap" && child.NamespaceUri == WordNamespace);
        var type = Attribute(wrap, "type");
        var side = Attribute(wrap, "side");
        return type switch
        {
            "square" or "tight" or "through" => side switch
            {
                "left" => WrapMode.Left,
                "right" => WrapMode.Right,
                "largest" => WrapMode.Optimal,
                _ => WrapMode.Parallel,
            },
            "topAndBottom" => WrapMode.TopAndBottom,
            _ => WrapMode.Through,
        };
    }

    private static string? Attribute(OpenXmlElement? element, string name) =>
        element?.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == name).Value;
}
