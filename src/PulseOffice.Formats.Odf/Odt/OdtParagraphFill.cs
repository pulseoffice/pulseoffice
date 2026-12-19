using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed class OdtParagraphFill(OdfShapeStyleMapper fills, OdtMeasure measure) : OdtXml
{
    public void Write(XElement properties, ShapeFill fill, OdfShapeStyleMapper target, string name)
    {
        if (!fill.IsVisible)
        {
            properties.Add(new XAttribute(Fo + "background-color", "transparent"), new XAttribute(Draw + "fill", "none"));
            return;
        }
        if (fill.RepresentativeArgb is { } representative) properties.Add(new XAttribute(Fo + "background-color", measure.Hex(representative | 0xFF000000)));
        if (fill is { Kind: ShapeFillKind.Solid, Opacity: >= 1 }) return;
        target.WriteFill(properties, name, fill);
    }

    public ShapeFill? Read(XElement properties, IReadOnlyDictionary<string, XElement> drawings)
    {
        var kind = (string?)properties.Attribute(Draw + "fill");
        if (kind == "none") return ShapeFill.None;
        if (kind is not null && (kind != "solid" || properties.Attribute(Draw + "opacity") is not null || properties.Attribute(Fo + "background-color") is null))
            return fills.ReadFill(properties, drawings);
        return measure.Fill((string?)properties.Attribute(Fo + "background-color")) is { } argb ? ShapeFill.FromArgb(argb) : null;
    }
}
