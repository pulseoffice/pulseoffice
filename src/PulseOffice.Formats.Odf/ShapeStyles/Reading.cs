using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed record GraphicReadContext(
    XElement Graphic, XElement Style, IReadOnlyDictionary<string, XElement> Definitions,
    OdfShapeVocabulary Vocabulary, OdfMeasure Measure)
{
    public string? Get(XName attribute) => (string?)Graphic.Attribute(attribute);

    public XElement? Defined(XName attribute) =>
        Get(attribute) is { } name && Definitions.TryGetValue(name, out var found) ? found : null;
}

internal abstract class GraphicPropertyReader
{
    public abstract ShapeStyle Read(GraphicReadContext context, ShapeStyle style);
}

internal sealed class FillPropertyReader : GraphicPropertyReader
{
    private readonly PulseOffice.Drawing.Assets.ImageHeader _header = new();

    private readonly OdfComplexColours _themed = new();

    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        var kind = context.Vocabulary.Fills.Value(context.Get(Namespaces.Draw + "fill"));
        var fill = ShapeFill.Default with
        {
            Kind = kind,
            ColorHex = context.Get(Namespaces.Draw + "fill-color") ?? ShapeFill.Default.ColorHex,
            Opacity = context.Measure.ParseFraction(context.Get(Namespaces.Draw + "opacity"), 1),
        };

        if (kind is ShapeFillKind.Solid) fill = fill with { Theme = _themed.Read(context.Graphic.Element(OdfComplexColours.Fill), fill.ColorHex) };

        if (kind is ShapeFillKind.Gradient && context.Defined(Namespaces.Draw + "fill-gradient-name") is { } gradient)
            fill = fill with { Gradient = Gradient(context, gradient) };

        if (kind is ShapeFillKind.Hatch && context.Defined(Namespaces.Draw + "fill-hatch-name") is { } hatch)
            fill = fill with
            {
                Hatch = Hatch(context, hatch) with
                {
                    BackgroundHex = context.Get(Namespaces.Draw + "fill-hatch-solid") == "true" ? context.Get(Namespaces.Draw + "fill-color") : null,
                },
            };

        if (kind is ShapeFillKind.Bitmap)
            fill = Bitmap(context) is { } bitmap ? fill with { Bitmap = bitmap } : fill with { Kind = ShapeFillKind.Solid };

        return style with { Fill = fill };
    }

    private double? Ratio(string? value) =>
        value is { Length: > 1 } text && text.EndsWith('%')
        && double.TryParse(text[..^1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var percent) && percent > 0
            ? percent / 100 : null;

    private ShapeBitmap? Bitmap(GraphicReadContext context)
    {
        if (context.Defined(Namespaces.Draw + "fill-image-name")?.Element(Namespaces.Office + "binary-data")?.Value is not { Length: > 0 } encoded) return null;
        byte[] data;
        try
        {
            data = Convert.FromBase64String(encoded.Trim());
        }
        catch (FormatException)
        {
            return null;
        }
        var repeat = context.Get(Namespaces.Style + "repeat") ?? "repeat";
        var scaled = context.Get(context.Vocabulary.PulseShape + "fill-image-scale-x") is not null || context.Get(context.Vocabulary.PulseShape + "fill-image-scale-y") is not null;
        var bitmap = new ShapeBitmap
        {
            Data = data,
            MediaType = _header.MediaType(data) ?? "image/png",
            Tiled = repeat == "repeat",
            TileWidth = scaled ? Foundation.Units.Twip.Zero : Ratio(context.Get(Namespaces.Draw + "fill-image-width")) is null ? context.Measure.ParseLength(context.Get(Namespaces.Draw + "fill-image-width"), Foundation.Units.Twip.Zero) : Foundation.Units.Twip.Zero,
            TileHeight = scaled ? Foundation.Units.Twip.Zero : Ratio(context.Get(Namespaces.Draw + "fill-image-height")) is null ? context.Measure.ParseLength(context.Get(Namespaces.Draw + "fill-image-height"), Foundation.Units.Twip.Zero) : Foundation.Units.Twip.Zero,
            TileWidthRatio = scaled ? 0 : Ratio(context.Get(Namespaces.Draw + "fill-image-width")) ?? 0,
            TileHeightRatio = scaled ? 0 : Ratio(context.Get(Namespaces.Draw + "fill-image-height")) ?? 0,
            CropLeft = Fraction(context, "fill-image-crop-left"),
            CropTop = Fraction(context, "fill-image-crop-top"),
            CropRight = Fraction(context, "fill-image-crop-right"),
            CropBottom = Fraction(context, "fill-image-crop-bottom"),
            TileScaleX = context.Get(context.Vocabulary.PulseShape + "fill-image-scale-x") is { } sx ? context.Measure.ParseNumber(sx, 1) : 1,
            TileScaleY = context.Get(context.Vocabulary.PulseShape + "fill-image-scale-y") is { } sy ? context.Measure.ParseNumber(sy, 1) : 1,
            TileOffsetX = context.Measure.ParseLength(context.Get(context.Vocabulary.PulseShape + "fill-image-offset-x"), Foundation.Units.Twip.Zero),
            TileOffsetY = context.Measure.ParseLength(context.Get(context.Vocabulary.PulseShape + "fill-image-offset-y"), Foundation.Units.Twip.Zero),
            TileAlignment = _referencePoints.FirstOrDefault(pair => pair.Odf == context.Get(Namespaces.Draw + "fill-image-ref-point")).Token,
            TileFlip = context.Get(context.Vocabulary.PulseShape + "fill-image-flip"),
        };
        return bitmap.Tiled ? NativeOffsets(context, bitmap) : bitmap;
    }

    private ShapeBitmap NativeOffsets(GraphicReadContext context, ShapeBitmap bitmap)
    {
        var natural = _header.NaturalTwips(bitmap.Data);
        var width = bitmap.TileWidth.Value > 0 ? bitmap.TileWidth.Value : bitmap.TileWidthRatio > 0 ? 0 : natural?.Width * Math.Abs(bitmap.TileScaleX) ?? 0;
        var height = bitmap.TileHeight.Value > 0 ? bitmap.TileHeight.Value : bitmap.TileHeightRatio > 0 ? 0 : natural?.Height * Math.Abs(bitmap.TileScaleY) ?? 0;
        if (context.Get(context.Vocabulary.PulseShape + "fill-image-offset-x") is null && width > 0
            && context.Measure.ParsePercent(context.Get(Namespaces.Draw + "fill-image-ref-point-x"), 0) is var x and not 0)
            bitmap = bitmap with { TileOffsetX = new Foundation.Units.Twip((int)Math.Round(x * width)) };
        if (context.Get(context.Vocabulary.PulseShape + "fill-image-offset-y") is null && height > 0
            && context.Measure.ParsePercent(context.Get(Namespaces.Draw + "fill-image-ref-point-y"), 0) is var y and not 0)
            bitmap = bitmap with { TileOffsetY = new Foundation.Units.Twip((int)Math.Round(y * height)) };
        return bitmap;
    }

    private double Fraction(GraphicReadContext context, string name) => Math.Clamp(context.Measure.ParseNumber(context.Get(context.Vocabulary.PulseShape + name), 0), -10, 1);

    private readonly (string Token, string Odf)[] _referencePoints =
    [
        ("tl", "top-left"), ("t", "top"), ("tr", "top-right"), ("l", "left"), ("ctr", "center"), ("r", "right"), ("bl", "bottom-left"), ("b", "bottom"), ("br", "bottom-right"),
    ];

    private ShapeGradient Gradient(GraphicReadContext context, XElement element)
    {
        var measure = context.Measure;
        string? Attr(string name) => (string?)element.Attribute(Namespaces.Draw + name);

        return new ShapeGradient
        {
            Kind = context.Vocabulary.Gradients.Value(Attr("style")),
            AngleDegrees = context.Vocabulary.GradientAngles.FromOdf(context.Vocabulary.GradientAngles.Parse(Attr("angle"))),
            Stops = _themed.Linked(element.Elements(Namespaces.Loext + "gradient-stop").Select(stop => new GradientStop(
                    (string?)stop.Attribute(Namespaces.Loext + "color-value") ?? "#000000",
                    Math.Clamp(measure.ParseNumber((string?)stop.Attribute(Namespaces.Svg + "offset"), 0), 0, 1),
                    measure.ParseFraction((string?)stop.Attribute(context.Vocabulary.PulseShape + "opacity"), 1))).ToList() is { Count: >= 2 } stops
                ? stops
                : Faded(context, [new(Attr("start-color") ?? "#FFFFFF", 0), new(Attr("end-color") ?? "#000000", 1)]), (string?)element.Attribute(context.Vocabulary.PulseShape + "theme-stops")),
            Border = measure.ParseFraction(Attr("border"), 0),
            CentreX = measure.ParseFraction(Attr("cx"), 0.5),
            CentreY = measure.ParseFraction(Attr("cy"), 0.5),
            Scaled = (string?)element.Attribute(context.Vocabulary.PulseShape + "scaled") != "false",
        };
    }

    private IReadOnlyList<GradientStop> Faded(GraphicReadContext context, IReadOnlyList<GradientStop> stops)
    {
        if (context.Defined(Namespaces.Draw + "opacity-name") is not { } opacity) return stops;
        var start = context.Measure.ParseFraction((string?)opacity.Attribute(Namespaces.Draw + "start"), 1);
        var end = context.Measure.ParseFraction((string?)opacity.Attribute(Namespaces.Draw + "end"), 1);
        return [stops[0] with { Opacity = start }, stops[^1] with { Opacity = end }];
    }

    private ShapeHatch Hatch(GraphicReadContext context, XElement element)
    {
        var measure = context.Measure;
        string? Attr(string name) => (string?)element.Attribute(Namespaces.Draw + name);

        return new ShapeHatch
        {
            Kind = context.Vocabulary.Hatches.Value(Attr("style")),
            ColorHex = Attr("color") ?? ShapeHatch.Default.ColorHex,
            Distance = measure.ParseLength(Attr("distance"), ShapeHatch.Default.Distance),
            AngleDegrees = measure.ParseNumber(Attr("rotation"), 450) % 3600 / 10,
            Preset = (string?)element.Attribute(context.Vocabulary.PulseShape + "preset"),
        };
    }
}

internal sealed class LinePropertyReader(ArrowMarkers markers) : GraphicPropertyReader
{
    private readonly OdfComplexColours _themed = new();

    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        var measure = context.Measure;

        return style with
        {
            Line = ShapeLine.Default with
            {
                Dash = context.Get(Namespaces.Draw + "stroke") switch
                {
                    "none" => ShapeStrokeStyle.None,
                    "dash" => Dash(context),
                    _ => ShapeStrokeStyle.Solid,
                },
                ColorHex = context.Get(Namespaces.Svg + "stroke-color") ?? ShapeLine.Default.ColorHex,
                Theme = _themed.Read(context.Graphic.Element(OdfComplexColours.Stroke), context.Get(Namespaces.Svg + "stroke-color") ?? ShapeLine.Default.ColorHex),
                Width = measure.ParseLength(context.Get(Namespaces.Svg + "stroke-width"), ShapeLine.Default.Width),
                Opacity = measure.ParseFraction(context.Get(Namespaces.Svg + "stroke-opacity"), 1),
                Join = context.Vocabulary.Joins.Value(context.Get(Namespaces.Svg + "stroke-linejoin")),
                Cap = context.Vocabulary.Caps.Value(context.Get(Namespaces.Svg + "stroke-linecap")),
                StartArrow = markers.Read(context.Get(Namespaces.Draw + "marker-start")),
                EndArrow = markers.Read(context.Get(Namespaces.Draw + "marker-end")),
                ArrowScale = ArrowScale(context),
                CustomDash = CustomDash(context),
            },
        };
    }

    private const double SmallestArrowScale = 0.1;

    private const double LargestArrowScale = 10;

    private readonly OdfDashPatterns _dashes = new();

    private ShapeDashPattern? CustomDash(GraphicReadContext context)
    {
        if (context.Get(Namespaces.Draw + "stroke") != "dash" || context.Defined(Namespaces.Draw + "stroke-dash") is not { } dash) return null;
        var pattern = _dashes.Read(dash, context.Measure);
        return pattern == _dashes.Preset(_dashes.Nearest(pattern)) ? null : pattern;
    }

    private double ArrowScale(GraphicReadContext context)
    {
        var measure = context.Measure;
        var width = measure.ParseLength(context.Get(Namespaces.Svg + "stroke-width"), ShapeLine.Default.Width).Value;
        var marker = context.Get(Namespaces.Draw + "marker-end-width") ?? context.Get(Namespaces.Draw + "marker-start-width");
        if (marker is null || width <= 0) return 1;
        return Math.Clamp(Math.Round(measure.ParseLength(marker, new Foundation.Units.Twip(width * 4)).Value / (width * 4.0), 2), SmallestArrowScale, LargestArrowScale);
    }

    private ShapeStrokeStyle Dash(GraphicReadContext context) =>
        context.Defined(Namespaces.Draw + "stroke-dash") is { } dash ? _dashes.Nearest(_dashes.Read(dash, context.Measure)) : ShapeStrokeStyle.Dashed;
}

internal sealed class ShadowPropertyReader : GraphicPropertyReader
{
    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        if (context.Get(Namespaces.Draw + "shadow") != "visible") return style;

        var measure = context.Measure;
        var fallback = ShapeShadow.Default;
        return style with
        {
            Shadow = fallback with
            {
                Enabled = true,
                OffsetX = measure.ParseLength(context.Get(Namespaces.Draw + "shadow-offset-x"), fallback.OffsetX),
                OffsetY = measure.ParseLength(context.Get(Namespaces.Draw + "shadow-offset-y"), fallback.OffsetY),
                ColorHex = context.Get(Namespaces.Draw + "shadow-color") ?? fallback.ColorHex,
                Opacity = measure.ParseFraction(context.Get(Namespaces.Draw + "shadow-opacity"), fallback.Opacity),
                Blur = measure.ParseLength(context.Get(Namespaces.Loext + "shadow-blur"), fallback.Blur),
                ScaleX = Number(context, "shadow-scale-x", 1),
                ScaleY = Number(context, "shadow-scale-y", 1),
                SkewX = Number(context, "shadow-skew-x", 0),
                SkewY = Number(context, "shadow-skew-y", 0),
                Alignment = context.Get(context.Vocabulary.PulseShape + "shadow-alignment"),
                Preset = context.Get(context.Vocabulary.PulseShape + "shadow-preset"),
            },
        };
    }

    private double Number(GraphicReadContext context, string name, double fallback) =>
        double.TryParse(context.Get(context.Vocabulary.PulseShape + name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : fallback;
}

internal sealed class InnerShadowPropertyReader : GraphicPropertyReader
{
    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        var pulse = context.Vocabulary.PulseShape;
        if (context.Get(pulse + "inner-shadow-color") is not { } colour) return style;
        var measure = context.Measure;
        var fallback = ShapeShadow.InnerDefault;
        return style with
        {
            InnerShadow = fallback with
            {
                Enabled = true,
                ColorHex = colour,
                Opacity = measure.ParseFraction(context.Get(pulse + "inner-shadow-opacity"), fallback.Opacity),
                OffsetX = measure.ParseLength(context.Get(pulse + "inner-shadow-offset-x"), fallback.OffsetX),
                OffsetY = measure.ParseLength(context.Get(pulse + "inner-shadow-offset-y"), fallback.OffsetY),
                Blur = measure.ParseLength(context.Get(pulse + "inner-shadow-blur"), fallback.Blur),
            },
        };
    }
}

internal sealed class ReflectionPropertyReader : GraphicPropertyReader
{
    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        var pulse = context.Vocabulary.PulseShape;
        if (context.Get(pulse + "reflection-start-opacity") is not { } start) return style;
        var measure = context.Measure;
        var fallback = ShapeReflection.Default;
        return style with
        {
            Reflection = fallback with
            {
                Enabled = true,
                StartOpacity = measure.ParseFraction(start, fallback.StartOpacity),
                EndOpacity = measure.ParseFraction(context.Get(pulse + "reflection-end-opacity"), fallback.EndOpacity),
                EndPosition = measure.ParseFraction(context.Get(pulse + "reflection-end-position"), fallback.EndPosition),
                Distance = measure.ParseLength(context.Get(pulse + "reflection-distance"), fallback.Distance),
                Blur = measure.ParseLength(context.Get(pulse + "reflection-blur"), fallback.Blur),
            },
        };
    }
}

internal sealed class GlowPropertyReader : GraphicPropertyReader
{
    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        if (context.Get(Namespaces.Loext + "glow-radius") is not { } radius) return style;

        return style with
        {
            Glow = ShapeGlow.Default with
            {
                Enabled = true,
                Radius = context.Measure.ParseLength(radius, ShapeGlow.Default.Radius),
                ColorHex = context.Get(Namespaces.Loext + "glow-color") ?? ShapeGlow.Default.ColorHex,
                Opacity = 1 - context.Measure.ParseFraction(context.Get(Namespaces.Loext + "glow-transparency"), 0.4),
            },
        };
    }
}

internal sealed class SoftEdgePropertyReader : GraphicPropertyReader
{
    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style) =>
        style with { SoftEdge = context.Measure.ParseLength(context.Get(Namespaces.Loext + "softedge-radius"), Foundation.Units.Twip.Zero) };
}

internal sealed class BevelPropertyReader : GraphicPropertyReader
{
    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        var bevel = context.Get(context.Vocabulary.PulseShape + "bevel-style");
        if (bevel is null && context.Get(Namespaces.Draw + "extrusion") != "true") return style;

        var depth = context.Get(context.Vocabulary.PulseShape + "bevel-depth")
            ?? context.Get(Namespaces.Draw + "extrusion-depth")?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return style with
        {
            Bevel = ShapeBevel.Default with
            {
                Style = bevel is not null ? context.Vocabulary.Bevels.Value(bevel) : BevelStyle.Round,
                Depth = context.Measure.ParseLength(depth, ShapeBevel.Default.Depth),
            },
        };
    }
}

internal sealed class TextPropertyReader : GraphicPropertyReader
{
    private readonly TextCodecs.OdfTextLayouts _layouts = new();

    private const double SmallestSize = 1;

    private const double LargestSize = 4000;

    public override ShapeStyle Read(GraphicReadContext context, ShapeStyle style)
    {
        var text = context.Style.Element(Namespaces.Style + "text-properties");
        var paragraph = context.Style.Element(Namespaces.Style + "paragraph-properties");
        var measure = context.Measure;
        var fallback = ShapeTextStyle.Default;

        return style with
        {
            Text = fallback with
            {
                ColorHex = (string?)text?.Attribute(Namespaces.Fo + "color") ?? fallback.ColorHex,
                AutomaticColor = text?.Attribute(Namespaces.Fo + "color") is null || (string?)text.Attribute(Namespaces.Style + "use-window-font-color") == "true",
                Family = (string?)text?.Attribute(Namespaces.Fo + "font-family") ?? fallback.Family,
                Size = measure.ParseNumber(((string?)text?.Attribute(Namespaces.Fo + "font-size"))?.Replace("pt", string.Empty), fallback.Size) is > 0 and var size
                    ? Math.Min(Math.Max(size, SmallestSize), LargestSize)
                    : fallback.Size,
                Bold = (string?)text?.Attribute(Namespaces.Fo + "font-weight") == "bold",
                Italic = (string?)text?.Attribute(Namespaces.Fo + "font-style") == "italic",
                Underline = text?.Attribute(Namespaces.Style + "text-underline-style") is not null,
                Wrap = context.Get(Namespaces.Fo + "wrap-option") != "no-wrap",
                Inset = measure.ParseLength(context.Get(Namespaces.Fo + "padding"), fallback.Inset),
                Autofit = context.Get(Namespaces.Draw + "fit-to-size") == "shrink-to-fit" || context.Get(Namespaces.Style + "shrink-to-fit") == "true"
                    ? PulseOffice.Text.Rich.TextAutofit.ShrinkText
                    : context.Get(Namespaces.Draw + "auto-grow-height") == "true" ? PulseOffice.Text.Rich.TextAutofit.ResizeShape : PulseOffice.Text.Rich.TextAutofit.None,
                Horizontal = context.Vocabulary.ParagraphAlignment.Value((string?)paragraph?.Attribute(Namespaces.Fo + "text-align")),
                Vertical = context.Vocabulary.VerticalAlignment.Value(context.Get(Namespaces.Draw + "textarea-vertical-align")),
                RotationDegrees = measure.ParseAngle(context.Get(Namespaces.Style + "text-rotation-angle"), 0),
                Layout = _layouts.Read(context.Graphic) ?? fallback.Layout,
                Language = Language(text),
            },
        };
    }

    private static string? Language(XElement? text)
    {
        if ((string?)text?.Attribute(Namespaces.Fo + "language") is not { Length: > 0 } language || language is "zxx" or "none") return null;
        var parts = new[] { language, (string?)text!.Attribute(Namespaces.Fo + "script"), (string?)text.Attribute(Namespaces.Fo + "country") };
        return string.Join('-', parts.Where(part => part is { Length: > 0 } and not "none"));
    }
}

public sealed class OdfShapeStyleReader
{
    private readonly OdfShapeVocabulary _vocabulary = new();
    private readonly OdfMeasure _measure = new();
    private readonly IReadOnlyList<GraphicPropertyReader> _readers;
    private readonly FillPropertyReader _fill = new();

    public OdfShapeStyleReader()
    {
        var markers = new ArrowMarkers();
        _readers =
        [
            _fill, new LinePropertyReader(markers), new ShadowPropertyReader(), new InnerShadowPropertyReader(), new ReflectionPropertyReader(),
            new GlowPropertyReader(), new BevelPropertyReader(), new SoftEdgePropertyReader(), new TextPropertyReader(),
        ];
    }

    private readonly OdfGraphicStyleInheritance _inheritance = new();

    public ShapeFill ReadFill(XElement properties, IReadOnlyDictionary<string, XElement> definitions) =>
        _fill.Read(new GraphicReadContext(properties, properties, definitions, _vocabulary, _measure), ShapeStyle.Default).Fill;

    public ShapeStyle Read(XElement? style, IReadOnlyDictionary<string, XElement> definitions)
    {
        if (style is not null) style = _inheritance.Effective(style, definitions);
        if (style?.Element(Namespaces.Style + "graphic-properties") is not { } graphic) return ShapeStyle.Default;

        var context = new GraphicReadContext(graphic, style, definitions, _vocabulary, _measure);
        return _readers.Aggregate(ShapeStyle.Default, (current, reader) => reader.Read(context, current));
    }
}
