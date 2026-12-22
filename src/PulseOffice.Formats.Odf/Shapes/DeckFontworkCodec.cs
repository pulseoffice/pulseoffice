using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;

namespace PulseOffice.Formats.Odf;

internal sealed class DeckFontworkCodec(OdfShapeStyleReader styles, OdfFontworkText text) : DeckObjectCodec
{
    private readonly OdfFontworkGeometry _geometry = new();

    public XElement Build(ObjectElement element, PulseOffice.Drawing.Fontwork.FontworkObject fontwork, string styleName) =>
        Styled(Draw + "custom-shape", element, styleName,
            text.Paragraph(fontwork.Text),
            _geometry.Geometry(fontwork.Warp));

    public bool Reads(XElement node) => _geometry.IsFontwork(node);

    public ObjectElement Read(XElement node, string id, IReadOnlyDictionary<string, XElement> definitions)
    {
        var styleName = (string?)node.Attribute(Draw + "style-name");
        return new ObjectElement
        {
            Id = id,
            Bounds = Bounds(node),
            Content = new PulseOffice.Drawing.Fontwork.FontworkObject
            {
                Id = id,
                Text = text.Read(node),
                Warp = _geometry.WarpOf(node),
                Style = styles.Read(styleName is not null && definitions.TryGetValue(styleName, out var found) ? found : null, definitions),
            },
        };
    }
}
