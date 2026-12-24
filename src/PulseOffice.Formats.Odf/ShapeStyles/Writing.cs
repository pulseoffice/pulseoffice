using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed class GraphicDefinitions
{
    private readonly List<XElement> _items = [];

    public IReadOnlyList<XElement> Items => _items;

    public void Add(XElement definition) => _items.Add(definition);

    public bool Has(XName kind, string name) =>
        _items.Any(item => item.Name == kind && (string?)item.Attribute(Namespaces.Draw + "name") == name);

    public string Share(XName kind, string label, params object?[] content)
    {
        var candidate = new XElement(kind, content);
        if (_items.FirstOrDefault(item => item.Name == kind && Same(item, candidate)) is { } found)
            return (string)found.Attribute(Namespaces.Draw + "name")!;

        var number = _items.Count(item => item.Name == kind) + 1;
        while (Has(kind, $"{label}_20_{number}")) number++;
        var name = $"{label}_20_{number}";
        candidate.ReplaceAttributes(new object[] { new XAttribute(Namespaces.Draw + "name", name), new XAttribute(Namespaces.Draw + "display-name", $"{label} {number}") }.Concat(candidate.Attributes().ToList()));
        _items.Add(candidate);
        return name;
    }

    private bool Same(XElement existing, XElement candidate)
    {
        var stripped = new XElement(existing);
        stripped.Attribute(Namespaces.Draw + "name")?.Remove();
        stripped.Attribute(Namespaces.Draw + "display-name")?.Remove();
        return XNode.DeepEquals(Normal(stripped), Normal(candidate));
    }

    private XElement Normal(XElement element) =>
        new(element.Name, element.Attributes().OrderBy(attribute => attribute.Name.ToString(), StringComparer.Ordinal), element.Elements().Select(Normal), element.HasElements ? null : element.Value);
}

internal sealed record GraphicWriteContext(
    XElement Graphic, string Name, GraphicDefinitions Definitions, OdfShapeVocabulary Vocabulary, OdfMeasure Measure)
{
    public void Set(XName attribute, object value) => Graphic.Add(new XAttribute(attribute, value));

    public XElement Definition(XName kind, string name, params object[] content) =>
        new(kind, new XAttribute(Namespaces.Draw + "name", name), new XAttribute(Namespaces.Draw + "display-name", name), content);
}

internal abstract class GraphicPropertyWriter
{
    public abstract void Write(GraphicWriteContext context, ShapeStyle style);
}

internal sealed class FillPropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        var fill = style.Fill;
        var measure = context.Measure;

        context.Set(Namespaces.Draw + "fill", context.Vocabulary.Fills.Token(fill.Kind));
        if (fill.Kind is ShapeFillKind.Solid)
        {
            context.Set(Namespaces.Draw + "fill-color", measure.Colour(fill.ColorHex));
            context.Graphic.Add(_themed.Write(OdfComplexColours.Fill, fill.Theme, fill.ColorHex));
        }
        if (fill.Opacity < 1) context.Set(Namespaces.Draw + "opacity", measure.Percent(fill.Opacity));

        if (fill.Kind is ShapeFillKind.Gradient) Gradient(context, fill.Gradient);
        if (fill.Kind is ShapeFillKind.Hatch) Hatch(context, fill.Hatch);
        if (fill.Kind is ShapeFillKind.Bitmap && fill.Bitmap is { } bitmap) Bitmap(context, bitmap);
    }

    private readonly OdfComplexColours _themed = new();

    private readonly (string Token, string Odf)[] _referencePoints =
    [
        ("tl", "top-left"), ("t", "top"), ("tr", "top-right"), ("l", "left"), ("ctr", "center"), ("r", "right"), ("bl", "bottom-left"), ("b", "bottom"), ("br", "bottom-right"),
    ];

    private void Bitmap(GraphicWriteContext context, ShapeBitmap bitmap)
    {
        var name = context.Definitions.Share(Namespaces.Draw + "fill-image", "Image", new XElement(Namespaces.Office + "binary-data", Convert.ToBase64String(bitmap.Data)));
        context.Set(Namespaces.Draw + "fill-image-name", name);
        context.Set(Namespaces.Style + "repeat", bitmap.Tiled ? "repeat" : "stretch");
        if (bitmap.Tiled && bitmap.TileWidthRatio > 0) context.Set(Namespaces.Draw + "fill-image-width", context.Measure.Number(bitmap.TileWidthRatio * 100) + "%");
        else if (bitmap.Tiled && bitmap.TileWidth.Value > 0) context.Set(Namespaces.Draw + "fill-image-width", context.Measure.Length(bitmap.TileWidth));
        if (bitmap.Tiled && bitmap.TileHeightRatio > 0) context.Set(Namespaces.Draw + "fill-image-height", context.Measure.Number(bitmap.TileHeightRatio * 100) + "%");
        else if (bitmap.Tiled && bitmap.TileHeight.Value > 0) context.Set(Namespaces.Draw + "fill-image-height", context.Measure.Length(bitmap.TileHeight));
        var pulse = context.Vocabulary.PulseShape;
        var measure = context.Measure;
        if (bitmap.IsCropped)
        {
            context.Set(pulse + "fill-image-crop-left", measure.Number(bitmap.CropLeft));
            context.Set(pulse + "fill-image-crop-top", measure.Number(bitmap.CropTop));
            context.Set(pulse + "fill-image-crop-right", measure.Number(bitmap.CropRight));
            context.Set(pulse + "fill-image-crop-bottom", measure.Number(bitmap.CropBottom));
        }
        if (!bitmap.Tiled || !bitmap.HasTilePlacement) return;
        if (_referencePoints.FirstOrDefault(pair => pair.Token == bitmap.TileAlignment).Odf is { } point) context.Set(Namespaces.Draw + "fill-image-ref-point", point);
        NativeTilePlacement(context, bitmap);
        if (Math.Abs(bitmap.TileScaleX - 1) > 1e-6) context.Set(pulse + "fill-image-scale-x", measure.Number(bitmap.TileScaleX));
        if (Math.Abs(bitmap.TileScaleY - 1) > 1e-6) context.Set(pulse + "fill-image-scale-y", measure.Number(bitmap.TileScaleY));
        if (bitmap.TileOffsetX.Value != 0) context.Set(pulse + "fill-image-offset-x", measure.Length(bitmap.TileOffsetX));
        if (bitmap.TileOffsetY.Value != 0) context.Set(pulse + "fill-image-offset-y", measure.Length(bitmap.TileOffsetY));
        if (bitmap.TileFlip is "x" or "y" or "xy") context.Set(pulse + "fill-image-flip", bitmap.TileFlip);
    }

    private readonly PulseOffice.Drawing.Assets.ImageHeader _header = new();

    private void NativeTilePlacement(GraphicWriteContext context, ShapeBitmap bitmap)
    {
        var natural = _header.NaturalTwips(bitmap.Data);
        var scales = !bitmap.HasChosenTileSize && natural is not null;
        var width = bitmap.TileWidthRatio > 0 ? 0 : bitmap.TileWidth.Value > 0 ? bitmap.TileWidth.Value : (natural?.Width ?? 0) * (scales ? Math.Abs(bitmap.TileScaleX) : 1);
        var height = bitmap.TileHeightRatio > 0 ? 0 : bitmap.TileHeight.Value > 0 ? bitmap.TileHeight.Value : (natural?.Height ?? 0) * (scales ? Math.Abs(bitmap.TileScaleY) : 1);
        if (scales && (Math.Abs(bitmap.TileScaleX - 1) > 1e-6 || Math.Abs(bitmap.TileScaleY - 1) > 1e-6))
        {
            context.Set(Namespaces.Draw + "fill-image-width", context.Measure.Length(new Twip((int)Math.Round(width))));
            context.Set(Namespaces.Draw + "fill-image-height", context.Measure.Length(new Twip((int)Math.Round(height))));
        }
        if (bitmap.TileOffsetX.Value != 0 && width >= 1) context.Set(Namespaces.Draw + "fill-image-ref-point-x", RefPoint(context, bitmap.TileOffsetX.Value / width));
        if (bitmap.TileOffsetY.Value != 0 && height >= 1) context.Set(Namespaces.Draw + "fill-image-ref-point-y", RefPoint(context, bitmap.TileOffsetY.Value / height));
    }

    private static string RefPoint(GraphicWriteContext context, double share) =>
        context.Measure.Number((share % 1 + 1) % 1 * 100) + "%";

    private void Gradient(GraphicWriteContext context, ShapeGradient gradient)
    {
        var measure = context.Measure;
        var name = context.Definitions.Share(Namespaces.Draw + "gradient", "Gradient",
            new XAttribute(Namespaces.Draw + "style", context.Vocabulary.Gradients.Token(gradient.Kind)),
            new XAttribute(Namespaces.Draw + "start-color", measure.Colour(gradient.StartHex)),
            new XAttribute(Namespaces.Draw + "end-color", measure.Colour(gradient.EndHex)),
            new XAttribute(Namespaces.Draw + "start-intensity", "100%"),
            new XAttribute(Namespaces.Draw + "end-intensity", "100%"),
            new XAttribute(Namespaces.Draw + "angle", context.Vocabulary.GradientAngles.Format(context.Vocabulary.GradientAngles.ToOdf(gradient.AngleDegrees))),
            new XAttribute(Namespaces.Draw + "border", measure.Percent(gradient.Border)),
            new XAttribute(Namespaces.Draw + "cx", measure.Percent(gradient.CentreX)),
            new XAttribute(Namespaces.Draw + "cy", measure.Percent(gradient.CentreY)),
            _themed.Stops(gradient.Stops) is { } themed ? new XAttribute(context.Vocabulary.PulseShape + "theme-stops", themed) : null,
            gradient.Scaled ? null : new XAttribute(context.Vocabulary.PulseShape + "scaled", "false"),
            gradient.Stops.Count > 2 || gradient.HasStopOpacity ? gradient.Stops.Select(stop => new XElement(Namespaces.Loext + "gradient-stop",
                new XAttribute(Namespaces.Svg + "offset", measure.Number(stop.Position)),
                new XAttribute(Namespaces.Loext + "color-type", "rgb"),
                new XAttribute(Namespaces.Loext + "color-value", measure.Colour(stop.ColorHex)),
                stop.Opacity < 0.9995 ? new XAttribute(context.Vocabulary.PulseShape + "opacity", measure.Percent(stop.Opacity)) : null)) : Enumerable.Empty<XElement>());

        if (gradient.HasStopOpacity)
            context.Set(Namespaces.Draw + "opacity-name", context.Definitions.Share(Namespaces.Draw + "opacity", "Transparency",
                new XAttribute(Namespaces.Draw + "style", "linear"),
                new XAttribute(Namespaces.Draw + "start", measure.Percent(gradient.Stops[0].Opacity)),
                new XAttribute(Namespaces.Draw + "end", measure.Percent(gradient.Stops[^1].Opacity)),
                new XAttribute(Namespaces.Draw + "angle", context.Vocabulary.GradientAngles.Format(context.Vocabulary.GradientAngles.ToOdf(gradient.AngleDegrees)))));

        context.Set(Namespaces.Draw + "fill-gradient-name", name);
    }

    private void Hatch(GraphicWriteContext context, ShapeHatch hatch)
    {
        var measure = context.Measure;
        var name = context.Definitions.Share(Namespaces.Draw + "hatch", "Hatch",
            new XAttribute(Namespaces.Draw + "style", context.Vocabulary.Hatches.Token(hatch.Kind)),
            new XAttribute(Namespaces.Draw + "color", measure.Colour(hatch.ColorHex)),
            new XAttribute(Namespaces.Draw + "distance", measure.Length(hatch.Distance)),
            new XAttribute(Namespaces.Draw + "rotation",
                ((int)Math.Round(hatch.AngleDegrees * 10)).ToString(CultureInfo.InvariantCulture)),
            hatch.Preset is { Length: > 0 } preset ? new XAttribute(context.Vocabulary.PulseShape + "preset", preset) : null);

        context.Set(Namespaces.Draw + "fill-hatch-name", name);

        if (hatch.BackgroundHex is not { } background) return;
        context.Set(Namespaces.Draw + "fill-hatch-solid", "true");
        context.Set(Namespaces.Draw + "fill-color", measure.Colour(background));
    }
}

internal sealed class LinePropertyWriter(ArrowMarkers markers) : GraphicPropertyWriter
{
    private readonly OdfComplexColours _themed = new();

    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        var line = style.Line;
        var measure = context.Measure;

        context.Set(Namespaces.Draw + "stroke", line.Dash switch
        {
            ShapeStrokeStyle.None => "none",
            ShapeStrokeStyle.Solid => "solid",
            _ => "dash",
        });

        if (line.Dash is not ShapeStrokeStyle.None and not ShapeStrokeStyle.Solid) Dash(context, line.CustomDash ?? _dashes.Preset(line.Dash));

        context.Set(Namespaces.Svg + "stroke-color", measure.Colour(line.ColorHex));
        if (line.Dash is not ShapeStrokeStyle.None) context.Graphic.Add(_themed.Write(OdfComplexColours.Stroke, line.Theme, line.ColorHex));
        context.Set(Namespaces.Svg + "stroke-width", measure.Length(line.Width));
        if (line.Opacity < 1) context.Set(Namespaces.Svg + "stroke-opacity", measure.Percent(line.Opacity));
        context.Set(Namespaces.Svg + "stroke-linejoin", context.Vocabulary.Joins.Token(line.Join));
        context.Set(Namespaces.Svg + "stroke-linecap", context.Vocabulary.Caps.Token(line.Cap));

        Marker(context, line, line.StartArrow, "start");
        Marker(context, line, line.EndArrow, "end");
    }

    private readonly OdfDashPatterns _dashes = new();

    private void Dash(GraphicWriteContext context, ShapeDashPattern pattern)
    {
        var name = context.Definitions.Share(Namespaces.Draw + "stroke-dash", "Dash", _dashes.Attributes(pattern, context.Measure));
        context.Set(Namespaces.Draw + "stroke-dash", name);
    }

    private void Marker(GraphicWriteContext context, ShapeLine line, ArrowEnd arrow, string side)
    {
        if (arrow is ArrowEnd.None) return;

        var marker = markers.For(arrow);
        if (!context.Definitions.Has(Namespaces.Draw + "marker", marker.Name))
            context.Definitions.Add(context.Definition(Namespaces.Draw + "marker", marker.Name,
                new XAttribute(Namespaces.Svg + "viewBox", "0 0 20 30"),
                new XAttribute(Namespaces.Svg + "d", marker.Path)));

        context.Set(Namespaces.Draw + $"marker-{side}", marker.Name);
        context.Set(Namespaces.Draw + $"marker-{side}-width",
            context.Measure.Length(new Twip((int)(line.Width.Value * 4 * line.ArrowScale))));
    }
}

internal sealed class ShadowPropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        var shadow = style.Shadow;
        var measure = context.Measure;

        context.Set(Namespaces.Draw + "shadow", shadow.Enabled ? "visible" : "hidden");
        if (!shadow.Enabled) return;

        context.Set(Namespaces.Draw + "shadow-offset-x", measure.Length(shadow.OffsetX));
        context.Set(Namespaces.Draw + "shadow-offset-y", measure.Length(shadow.OffsetY));
        context.Set(Namespaces.Draw + "shadow-color", measure.Colour(shadow.ColorHex));
        context.Set(Namespaces.Draw + "shadow-opacity", measure.Percent(shadow.Opacity));
        context.Set(Namespaces.Loext + "shadow-blur", measure.Length(shadow.Blur));
        var pulse = context.Vocabulary.PulseShape;
        if (shadow.IsPerspective)
        {
            context.Set(pulse + "shadow-scale-x", measure.Number(shadow.ScaleX));
            context.Set(pulse + "shadow-scale-y", measure.Number(shadow.ScaleY));
            context.Set(pulse + "shadow-skew-x", measure.Number(shadow.SkewX));
            context.Set(pulse + "shadow-skew-y", measure.Number(shadow.SkewY));
        }
        if (shadow.Alignment is { Length: > 0 } alignment) context.Set(pulse + "shadow-alignment", alignment);
        if (shadow.Preset is { Length: > 0 } preset) context.Set(pulse + "shadow-preset", preset);
    }
}

internal sealed class InnerShadowPropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        var shadow = style.InnerShadow;
        if (!shadow.Enabled) return;
        var measure = context.Measure;
        var pulse = context.Vocabulary.PulseShape;
        context.Set(pulse + "inner-shadow-color", measure.Colour(shadow.ColorHex));
        context.Set(pulse + "inner-shadow-opacity", measure.Percent(shadow.Opacity));
        context.Set(pulse + "inner-shadow-offset-x", measure.Length(shadow.OffsetX));
        context.Set(pulse + "inner-shadow-offset-y", measure.Length(shadow.OffsetY));
        context.Set(pulse + "inner-shadow-blur", measure.Length(shadow.Blur));
    }
}

internal sealed class ReflectionPropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        var reflection = style.Reflection;
        if (!reflection.Enabled) return;
        var measure = context.Measure;
        var pulse = context.Vocabulary.PulseShape;
        context.Set(pulse + "reflection-start-opacity", measure.Percent(reflection.StartOpacity));
        context.Set(pulse + "reflection-end-opacity", measure.Percent(reflection.EndOpacity));
        context.Set(pulse + "reflection-end-position", measure.Percent(reflection.EndPosition));
        context.Set(pulse + "reflection-distance", measure.Length(reflection.Distance));
        context.Set(pulse + "reflection-blur", measure.Length(reflection.Blur));
    }
}

internal sealed class GlowPropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        if (!style.Glow.Enabled) return;

        var measure = context.Measure;
        context.Set(Namespaces.Loext + "glow-radius", measure.Length(style.Glow.Radius));
        context.Set(Namespaces.Loext + "glow-color", measure.Colour(style.Glow.ColorHex));
        context.Set(Namespaces.Loext + "glow-transparency", measure.Percent(1 - style.Glow.Opacity));
    }
}

internal sealed class SoftEdgePropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        if (style.SoftEdge.Value > 0) context.Set(Namespaces.Loext + "softedge-radius", context.Measure.Length(style.SoftEdge));
    }
}

internal sealed class BevelPropertyWriter : GraphicPropertyWriter
{
    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        if (!style.Bevel.Enabled) return;

        context.Set(context.Vocabulary.PulseShape + "bevel-style", context.Vocabulary.Bevels.Token(style.Bevel.Style));
        context.Set(context.Vocabulary.PulseShape + "bevel-depth", context.Measure.Length(style.Bevel.Depth));
    }
}

internal sealed class TextAreaPropertyWriter : GraphicPropertyWriter
{
    private readonly TextCodecs.OdfTextLayouts _layouts = new();

    public override void Write(GraphicWriteContext context, ShapeStyle style)
    {
        var text = style.Text;

        context.Set(Namespaces.Draw + "auto-grow-width", "false");
        context.Set(Namespaces.Draw + "auto-grow-height", text.Autofit == PulseOffice.Text.Rich.TextAutofit.ResizeShape ? "true" : "false");
        if (text.Autofit == PulseOffice.Text.Rich.TextAutofit.ShrinkText)
        {
            context.Set(Namespaces.Draw + "fit-to-size", "shrink-to-fit");
            context.Set(Namespaces.Style + "shrink-to-fit", "true");
        }
        context.Set(Namespaces.Fo + "wrap-option", text.Wrap ? "wrap" : "no-wrap");
        context.Set(Namespaces.Fo + "padding", context.Measure.Length(text.Inset));
        context.Set(Namespaces.Draw + "textarea-horizontal-align", context.Vocabulary.AreaAlignment.Token(text.Horizontal));
        context.Set(Namespaces.Draw + "textarea-vertical-align", context.Vocabulary.VerticalAlignment.Token(text.Vertical));

        if (Math.Abs(text.RotationDegrees) > 0.001)
            context.Set(Namespaces.Style + "text-rotation-angle", context.Measure.Number(text.RotationDegrees));
        context.Graphic.Add(_layouts.Write(text.Layout));
    }
}

internal sealed class ShapeTextPropertiesBuilder(OdfMeasure measure)
{
    public XElement Build(ShapeTextStyle text)
    {
        var properties = new XElement(Namespaces.Style + "text-properties",
            new XAttribute(Namespaces.Fo + "color", measure.Colour(text.ColorHex)),
            new XAttribute(Namespaces.Fo + "font-family", text.Family),
            new XAttribute(Namespaces.Fo + "font-size", $"{measure.Number(text.Size)}pt"));

        if (text.AutomaticColor) properties.Add(new XAttribute(Namespaces.Style + "use-window-font-color", "true"));
        if (text.Bold) properties.Add(new XAttribute(Namespaces.Fo + "font-weight", "bold"));
        if (text.Italic) properties.Add(new XAttribute(Namespaces.Fo + "font-style", "italic"));
        if (text.Underline) properties.Add(new XAttribute(Namespaces.Style + "text-underline-style", "solid"));
        if (text.Language is { Length: > 0 } language) AddLanguage(properties, language);
        return properties;
    }

    private static void AddLanguage(XElement properties, string language)
    {
        var parts = language.Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;
        properties.Add(new XAttribute(Namespaces.Fo + "language", parts[0]));
        if (parts.Length > 2) properties.Add(new XAttribute(Namespaces.Fo + "script", parts[1]));
        if (parts.Length > 1) properties.Add(new XAttribute(Namespaces.Fo + "country", parts[^1]));
    }
}
