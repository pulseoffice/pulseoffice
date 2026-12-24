using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfTextBackdrops(OdfShapeStyleReader styles)
{
    private static readonly XNamespace Style = OdfPackage.Namespaces.Style;
    private static readonly XNamespace Draw = OdfPackage.Namespaces.Draw;

    public TextBackdrop? Read(XElement frame, IReadOnlyDictionary<string, XElement> definitions, IReadOnlyDictionary<string, XElement>? presentation = null)
    {
        XElement? style = null;
        if ((string?)frame.Attribute(Draw + "style-name") is { } name) definitions.TryGetValue(name, out style);
        if (style is null && (string?)frame.Attribute(OdfPackage.Namespaces.Presentation + "style-name") is { } named) presentation?.TryGetValue(named, out style);
        if (style is null) return null;
        var graphic = style.Element(Style + "graphic-properties");
        var filled = (string?)graphic?.Attribute(Draw + "fill") is { } fill && fill != "none";
        var stroked = (string?)graphic?.Attribute(Draw + "stroke") is { } stroke && stroke != "none";
        var read = styles.Read(style, definitions);
        var effected = read.Shadow.Enabled || read.Glow.Enabled || read.SoftEdge.Value > 0 || read.Bevel.Enabled || read.Extrusion.Enabled;
        if (!filled && !stroked && !effected) return null;
        return new TextBackdrop(ShapeKind.Rectangle, read with
        {
            Fill = filled ? read.Fill : ShapeFill.None,
            Line = stroked ? read.Line : read.Line with { Dash = ShapeStrokeStyle.None },
            Text = ShapeTextStyle.Default,
        });
    }

    public void Write(XElement graphic, TextBackdrop backdrop, string name, OdfShapeStyleMapper mapper)
    {
        var built = mapper.Build(name, backdrop.Style).Element(Style + "graphic-properties");
        foreach (var attribute in built?.Attributes() ?? [])
            if (Paints(attribute.Name) && (graphic.Attribute(attribute.Name) is null || attribute.Name == Draw + "fill" || attribute.Name == Draw + "stroke"))
                graphic.SetAttributeValue(attribute.Name, attribute.Value);
        foreach (var linked in built?.Elements().Where(element => element.Name == OdfComplexColours.Fill || element.Name == OdfComplexColours.Stroke) ?? [])
        {
            graphic.Elements(linked.Name).Remove();
            graphic.Add(new XElement(linked));
        }
    }

    private bool Paints(XName name) =>
        !name.LocalName.StartsWith("textarea-", StringComparison.Ordinal) && !name.LocalName.StartsWith("auto-grow", StringComparison.Ordinal)
        && name.Namespace != OdfPackage.Namespaces.Fo && name.LocalName is not "wrap-option" and not "fit-to-size" and not "shrink-to-fit" and not "writing-mode";
}
