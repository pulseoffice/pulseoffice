using System.Xml.Linq;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfPictureFrames
{
    private static readonly XNamespace Style = Packaging.OdfPackage.Namespaces.Style;
    private static readonly XNamespace Draw = Packaging.OdfPackage.Namespaces.Draw;

    private readonly OdfShapeStyleReader _styles = new();
    private readonly OdfShapeVocabulary _vocabulary = new();

    private readonly OdfShapeStyleMapper _mapper = new();

    public void Write(XElement graphic, RasterImageObject image) => Write(graphic, image, "frame", _mapper);

    public RasterImageObject Read(RasterImageObject image, XElement? graphic) =>
        graphic is null ? image : Read(image, new XElement(Style + "style", new XElement(graphic)), new Dictionary<string, XElement>());

    public void Write(XElement graphic, RasterImageObject image, string name, OdfShapeStyleMapper mapper)
    {
        if (!image.IsFramed) return;
        var built = mapper.Build(name, image.Frame).Element(Style + "graphic-properties");
        foreach (var attribute in built?.Attributes() ?? [])
            if (Frames(attribute.Name)) graphic.SetAttributeValue(attribute.Name, attribute.Value);
        if (image.Clip != ShapeKind.Rectangle) graphic.SetAttributeValue(_vocabulary.PulseShape + "clip-shape", image.Clip.ToString());
    }

    public RasterImageObject Read(RasterImageObject image, XElement style, IReadOnlyDictionary<string, XElement> definitions)
    {
        var graphic = style.Element(Style + "graphic-properties");
        var stroked = (string?)graphic?.Attribute(Draw + "stroke") is { } stroke && stroke != "none";
        var read = _styles.Read(style, definitions);
        var clip = Enum.TryParse<ShapeKind>((string?)graphic?.Attribute(_vocabulary.PulseShape + "clip-shape"), out var kind) ? kind : ShapeKind.Rectangle;
        return image with
        {
            Clip = clip,
            Frame = RasterImageObject.Unframed with
            {
                Line = stroked ? read.Line : ShapeLine.None,
                Shadow = read.Shadow,
                InnerShadow = read.InnerShadow,
                Glow = read.Glow,
                Reflection = read.Reflection,
                SoftEdge = read.SoftEdge,
                Bevel = read.Bevel,
                Extrusion = read.Extrusion,
            },
        };
    }

    private bool Frames(XName name) =>
        name.Namespace != Packaging.OdfPackage.Namespaces.Fo && name.Namespace != Style
        && !name.LocalName.StartsWith("textarea-", StringComparison.Ordinal) && !name.LocalName.StartsWith("auto-grow", StringComparison.Ordinal)
        && !name.LocalName.StartsWith("fill", StringComparison.Ordinal) && name.LocalName is not "fit-to-size" and not "opacity";
}
