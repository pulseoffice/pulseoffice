using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfClippedPictures(IShapePresets presets, IShapeGeometry geometry, IArcFlattener flattener)
{
    private readonly EnhancedPathWriter _path = new();
    private readonly XName _picture = new OdfShapeVocabulary().PulseShape + "picture";
    private readonly XName _shape = Namespaces.Draw + "custom-shape";
    private readonly XName _frame = Namespaces.Draw + "frame";
    private readonly XName _image = Namespaces.Draw + "image";

    public OdfClippedPictures() : this(new ShapePresets(), new ShapeGeometry(), new ArcFlattener()) { }

    public XElement Shaped(XElement frame, ShapeKind clip, bool flipHorizontal = false, bool flipVertical = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Element(_image) is not { } image) return frame;
        var outline = geometry.Outline(new ShapeObject { Id = "clip", Shape = clip });
        return new XElement(_shape,
            frame.Attributes(),
            frame.Elements().Where(child => child.Name != _image),
            new XElement(_picture, image.Attributes(), image.Nodes()),
            new XElement(Namespaces.Draw + "enhanced-geometry",
                new XAttribute(Namespaces.Draw + "type", "ooxml-" + presets.OoxmlName(clip)),
                new XAttribute(Namespaces.Svg + "viewBox", $"0 0 {EnhancedPathWriter.ViewBox} {EnhancedPathWriter.ViewBox}"),
                flipHorizontal ? new XAttribute(Namespaces.Draw + "mirror-horizontal", "true") : null,
                flipVertical ? new XAttribute(Namespaces.Draw + "mirror-vertical", "true") : null,
                new XAttribute(Namespaces.Draw + "enhanced-path", _path.Write(flattener.Flatten(outline)))));
    }

    public XElement Framed(XElement node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Name != _shape || node.Element(_picture) is not { } picture) return node;
        return new XElement(_frame,
            node.Attributes(),
            new XElement(_image, picture.Attributes(), picture.Nodes()),
            node.Elements().Where(child => child != picture && child.Name != Namespaces.Draw + "enhanced-geometry" && child.Name != Namespaces.Text + "p"));
    }

    public void Restore(XContainer content)
    {
        ArgumentNullException.ThrowIfNull(content);
        foreach (var picture in content.Descendants(_picture).ToList())
            if (picture.Parent is { } node && node.Name == _shape) node.ReplaceWith(Framed(node));
    }
}
