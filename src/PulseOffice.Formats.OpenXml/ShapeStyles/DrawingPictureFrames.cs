using DocumentFormat.OpenXml;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using A = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class DrawingPictureFrames(XlsxShapeStyleMapper styles, DrawingPresetGeometry geometry)
{
    public DrawingPictureFrames() : this(new XlsxShapeStyleMapper(), new DrawingPresetGeometry())
    {
    }

    public RasterImageObject Read(RasterImageObject image, OpenXmlCompositeElement? properties)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (properties is null) return image;
        var preset = properties.GetFirstChild<A.PresetGeometry>();
        var clip = preset?.Preset?.InnerText is { } name and not "rect"
            ? geometry.Shaped(new ShapeObject { Id = image.Id, Shape = ShapeKind.Rectangle }, name, preset).Shape
            : ShapeKind.Rectangle;
        var read = styles.Read(properties, null);
        var outline = properties.GetFirstChild<A.Outline>() is { } line && line.HasChildren ? read.Line : ShapeLine.None;
        var frame = read with { Fill = ShapeFill.None, Line = outline, Text = ShapeTextStyle.Default };
        return image with { Clip = clip, Frame = frame };
    }

    public void Write(OpenXmlCompositeElement properties, RasterImageObject image)
    {
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(image);
        if (!image.IsFramed) return;
        if (image.Clip != ShapeKind.Rectangle && properties.GetFirstChild<A.PresetGeometry>() is { } preset)
            properties.ReplaceChild(geometry.Build(new ShapeObject { Id = image.Id, Shape = image.Clip }), preset);
        if (image.Frame.Line.Dash is not ShapeStrokeStyle.None) properties.Append(styles.Line(image.Frame.Line));
        if (styles.Effects(image.Frame) is { } effects) properties.Append(effects);
        if (styles.Scene(image.Frame) is { } scene) properties.Append(scene);
        if (styles.Bevel(image.Frame) is { } bevel) properties.Append(bevel);
    }
}
