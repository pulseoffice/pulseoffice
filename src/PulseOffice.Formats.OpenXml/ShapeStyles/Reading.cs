using DocumentFormat.OpenXml;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using A = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class DrawingColourReader
{
    public string? Hex(A.RgbColorModelHex? colour) =>
        colour?.Val?.Value is { Length: 6 } value ? "#" + value.ToUpperInvariant() : null;

    private readonly DrawingML.DrawingThemeMarks _marks = new();

    public ThemeColourLink? Theme(OpenXmlElement? colour) => _marks.Read(colour, HexOf(colour));

    public double Alpha(A.Alpha? alpha) => alpha?.Val?.Value is { } value ? Math.Clamp(value / 100000.0, 0, 1) : 1;

    public OpenXmlElement? Colour(OpenXmlElement container) =>
        container.ChildElements.FirstOrDefault(child => child is A.RgbColorModelHex or A.SystemColor);

    public string? HexOf(OpenXmlElement? colour) => colour switch
    {
        A.RgbColorModelHex rgb => Hex(rgb),
        A.SystemColor { LastColor.Value: { Length: 6 } last } => "#" + last.ToUpperInvariant(),
        _ => null,
    };

    public double AlphaOf(OpenXmlElement? colour) => Alpha(colour?.GetFirstChild<A.Alpha>());
}

internal sealed record DrawingReadContext(
    OpenXmlCompositeElement Properties, OpenXmlCompositeElement? Body, DrawingVocabulary Vocabulary, DrawingColourReader Colours)
{
    public A.EffectList? Effects => Properties.GetFirstChild<A.EffectList>();
}

internal abstract class DrawingPartReader
{
    public abstract ShapeStyle Read(DrawingReadContext context, ShapeStyle style);
}

internal abstract class FillKindReader
{
    public abstract ShapeFill? Read(OpenXmlCompositeElement properties, DrawingReadContext context);
}

internal sealed class NoFillReader : FillKindReader
{
    public override ShapeFill? Read(OpenXmlCompositeElement properties, DrawingReadContext context) =>
        properties.GetFirstChild<A.NoFill>() is not null ? ShapeFill.None : null;
}

internal sealed class GradientFillReader : FillKindReader
{
    public override ShapeFill? Read(OpenXmlCompositeElement properties, DrawingReadContext context)
    {
        if (properties.GetFirstChild<A.GradientFill>() is not { } gradient) return null;

        var colours = context.Colours;
        var read = gradient.Descendants<A.GradientStop>()
            .Select(stop => (Stop: stop, Colour: colours.Colour(stop)))
            .Select(pair => new GradientStop(colours.HexOf(pair.Colour) ?? "#FFFFFF", (pair.Stop.Position?.Value ?? 0) / 100000.0, colours.AlphaOf(pair.Colour)) { Theme = colours.Theme(pair.Colour) })
            .ToList();
        var shared = read.Count > 0 && read.All(stop => Math.Abs(stop.Opacity - read[0].Opacity) < 0.0005) ? read[0].Opacity : 1;
        var stops = read.Select(stop => stop with { Opacity = shared < 1 ? 1 : stop.Opacity }).ToList();
        var linear = gradient.GetFirstChild<A.LinearGradientFill>();
        var path = gradient.GetFirstChild<A.PathGradientFill>();

        return ShapeFill.Default with
        {
            Kind = ShapeFillKind.Gradient,
            Opacity = shared,
            Gradient = ShapeGradient.Default with
            {
                Kind = path is null ? GradientKind.Linear : path.Path?.InnerText == "rect" ? GradientKind.Rectangular : GradientKind.Radial,
                AngleDegrees = (linear?.Angle?.Value ?? 5400000) / 60000.0,
                Scaled = linear?.Scaled?.Value ?? true,
                Stops = stops.Count >= 2 ? stops : ShapeGradient.Default.Stops,
                CentreX = (path?.FillToRectangle?.Left?.Value ?? 50000) / 100000.0,
                CentreY = (path?.FillToRectangle?.Top?.Value ?? 50000) / 100000.0,
            },
        };
    }
}

internal sealed class PatternFillReader : FillKindReader
{
    public override ShapeFill? Read(OpenXmlCompositeElement properties, DrawingReadContext context)
    {
        if (properties.GetFirstChild<A.PatternFill>() is not { } pattern) return null;

        return ShapeFill.Default with
        {
            Kind = ShapeFillKind.Hatch,
            Hatch = context.Vocabulary.Patterns.Read(pattern.Preset?.InnerText, ShapeHatch.Default) with
            {
                ColorHex = context.Colours.Hex(pattern.ForegroundColor?.GetFirstChild<A.RgbColorModelHex>()) ?? ShapeHatch.Default.ColorHex,
                BackgroundHex = pattern.BackgroundColor?.GetFirstChild<A.RgbColorModelHex>() is { } background && context.Colours.Alpha(background.GetFirstChild<A.Alpha>()) > 0
                    ? context.Colours.Hex(background)
                    : null,
            },
        };
    }
}

internal sealed class BitmapFillReader(OoxmlPendingImages pending) : FillKindReader
{
    private readonly PulseOffice.Drawing.Assets.ImageHeader _header = new();

    public override ShapeFill? Read(OpenXmlCompositeElement properties, DrawingReadContext context)
    {
        if (properties.GetFirstChild<A.BlipFill>() is not { } fill || fill.Blip is not { } blip) return null;
        if ((pending.Data(blip) ?? Embedded(properties, blip.Embed?.Value)) is not { Length: > 0 } data) return null;

        var tile = fill.GetFirstChild<A.Tile>();
        var crop = fill.GetFirstChild<A.SourceRectangle>();
        double Share(Int32Value? value) => (value?.Value ?? 0) / 100000.0;
        return ShapeFill.Default with
        {
            Kind = ShapeFillKind.Bitmap,
            Opacity = blip.GetFirstChild<A.AlphaModulationFixed>()?.Amount?.Value is { } amount ? Math.Clamp(amount / 100000.0, 0, 1) : 1,
            Bitmap = new ShapeBitmap
            {
                Data = data,
                MediaType = _header.MediaType(data) ?? "image/png",
                Tiled = tile is not null || fill.GetFirstChild<A.Stretch>() is null,
                CropLeft = Share(crop?.Left),
                CropTop = Share(crop?.Top),
                CropRight = Share(crop?.Right),
                CropBottom = Share(crop?.Bottom),
                TileScaleX = tile?.HorizontalRatio?.Value is { } sx ? sx / 100000.0 : 1,
                TileScaleY = tile?.VerticalRatio?.Value is { } sy ? sy / 100000.0 : 1,
                TileOffsetX = new Emu(tile?.HorizontalOffset?.Value ?? 0).ToTwips(),
                TileOffsetY = new Emu(tile?.VerticalOffset?.Value ?? 0).ToTwips(),
                TileAlignment = tile?.Alignment?.InnerText,
                TileFlip = tile?.Flip?.InnerText,
            },
        };
    }

    private byte[]? Embedded(OpenXmlCompositeElement properties, string? id)
    {
        if (id is null || properties.Ancestors<OpenXmlPartRootElement>().FirstOrDefault()?.OpenXmlPart is not { } part) return null;
        if (!part.Parts.Any(pair => pair.RelationshipId == id) || part.GetPartById(id) is not { } image) return null;
        using var stream = image.GetStream();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

internal sealed class SolidFillReader : FillKindReader
{
    public override ShapeFill? Read(OpenXmlCompositeElement properties, DrawingReadContext context)
    {
        var colour = properties.GetFirstChild<A.SolidFill>()?.GetFirstChild<A.RgbColorModelHex>();
        return ShapeFill.Default with
        {
            ColorHex = context.Colours.Hex(colour) ?? ShapeFill.Default.ColorHex,
            Theme = context.Colours.Theme(colour),
            Opacity = context.Colours.Alpha(colour?.GetFirstChild<A.Alpha>()),
        };
    }
}

internal sealed class FillPartReader : DrawingPartReader
{
    private readonly IReadOnlyList<FillKindReader> _kinds = [new NoFillReader(), new GradientFillReader(), new PatternFillReader(), new BitmapFillReader(new OoxmlPendingImages()), new SolidFillReader()];

    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style) =>
        style with { Fill = _kinds.Select(kind => kind.Read(context.Properties, context)).First(fill => fill is not null)! };
}

internal sealed class LinePartReader : DrawingPartReader
{
    private readonly DrawingStyleFidelity _fidelity = new();

    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style)
    {
        if (context.Properties.GetFirstChild<A.Outline>() is not { } outline) return style with { Line = ShapeLine.Default };
        if (outline.GetFirstChild<A.NoFill>() is not null) return style with { Line = ShapeLine.None };

        var vocabulary = context.Vocabulary;
        var solid = outline.GetFirstChild<A.SolidFill>()?.GetFirstChild<A.RgbColorModelHex>();
        return style with
        {
            Line = ShapeLine.Default with
            {
                ColorHex = context.Colours.Hex(solid) ?? ShapeLine.Default.ColorHex,
                Theme = context.Colours.Theme(solid),
                Opacity = context.Colours.Alpha(solid?.GetFirstChild<A.Alpha>()),
                Width = outline.Width?.Value is { } width ? new Emu(width).ToTwips() : ShapeLine.Default.Width,
                Dash = Custom(outline) is { } custom ? custom.NearestPreset() : vocabulary.Dashes.Value(outline.GetFirstChild<A.PresetDash>()?.Val?.InnerText),
                CustomDash = Custom(outline),
                Cap = vocabulary.Caps.Value(outline.CapType?.InnerText),
                Join = outline.GetFirstChild<A.Miter>() is not null ? LineJoinStyle.Miter
                    : outline.GetFirstChild<A.LineJoinBevel>() is not null ? LineJoinStyle.Bevel
                    : LineJoinStyle.Round,
                StartArrow = Arrow(vocabulary, outline.GetFirstChild<A.HeadEnd>()?.Type?.InnerText),
                EndArrow = Arrow(vocabulary, outline.GetFirstChild<A.TailEnd>()?.Type?.InnerText),
                ArrowScale = _fidelity.ArrowScale(outline.GetFirstChild<A.TailEnd>()?.Width?.InnerText ?? outline.GetFirstChild<A.HeadEnd>()?.Width?.InnerText),
            },
        };
    }

    private ArrowEnd Arrow(DrawingVocabulary vocabulary, string? type) => type is null ? ArrowEnd.None : vocabulary.Arrows.Value(type);

    private ShapeDashPattern? Custom(A.Outline outline)
    {
        var stops = outline.GetFirstChild<A.CustomDash>()?.Elements<A.DashStop>()
            .Select(stop => (Dash: (stop.DashLength?.Value ?? 100000) / 100000.0, Space: (stop.SpaceLength?.Value ?? 100000) / 100000.0)).ToList();
        if (stops is not { Count: > 0 }) return null;
        var first = stops.TakeWhile(stop => Math.Abs(stop.Dash - stops[0].Dash) < 1e-9).Count();
        var rest = stops.Skip(first).ToList();
        return new ShapeDashPattern
        {
            Dots1 = first,
            Dots1Length = stops[0].Dash,
            Dots2 = rest.Count,
            Dots2Length = rest.Count > 0 ? rest[0].Dash : 0,
            Distance = stops[0].Space,
            Relative = true,
        };
    }
}

internal sealed class ShadowGeometryReader
{
    public ShapeShadow Read(OpenXmlCompositeElement effect, DrawingColourReader colours, ShapeShadow fallback, long? distanceValue, int? directionValue, long? blur)
    {
        var distance = distanceValue ?? 0;
        var direction = (directionValue ?? 0) / 60000.0 * Math.PI / 180;
        var colour = colours.Colour(effect);
        return fallback with
        {
            Enabled = true,
            ColorHex = colours.HexOf(colour) ?? fallback.ColorHex,
            Opacity = colours.AlphaOf(colour),
            Blur = new Emu(blur ?? 0).ToTwips(),
            OffsetX = new Emu((long)Math.Round(distance * Math.Cos(direction))).ToTwips(),
            OffsetY = new Emu((long)Math.Round(distance * Math.Sin(direction))).ToTwips(),
        };
    }
}

internal sealed class ShadowPartReader : DrawingPartReader
{
    private readonly ShadowGeometryReader _geometry = new();

    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style)
    {
        if (context.Effects?.GetFirstChild<A.OuterShadow>() is { } shadow)
            return style with
            {
                Shadow = _geometry.Read(shadow, context.Colours, ShapeShadow.Default, shadow.Distance?.Value, shadow.Direction?.Value, shadow.BlurRadius?.Value) with
                {
                    ScaleX = (shadow.HorizontalRatio?.Value ?? 100000) / 100000.0,
                    ScaleY = (shadow.VerticalRatio?.Value ?? 100000) / 100000.0,
                    SkewX = (shadow.HorizontalSkew?.Value ?? 0) / 60000.0,
                    SkewY = (shadow.VerticalSkew?.Value ?? 0) / 60000.0,
                    Alignment = shadow.Alignment?.InnerText,
                },
            };

        if (context.Effects?.GetFirstChild<A.PresetShadow>() is { } preset)
            return style with
            {
                Shadow = _geometry.Read(preset, context.Colours, ShapeShadow.Default, preset.Distance?.Value, preset.Direction?.Value, null) with
                {
                    Preset = preset.Preset?.InnerText,
                },
            };

        return style;
    }
}

internal sealed class InnerShadowPartReader : DrawingPartReader
{
    private readonly ShadowGeometryReader _geometry = new();

    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style) =>
        context.Effects?.GetFirstChild<A.InnerShadow>() is { } shadow
            ? style with { InnerShadow = _geometry.Read(shadow, context.Colours, ShapeShadow.InnerDefault, shadow.Distance?.Value, shadow.Direction?.Value, shadow.BlurRadius?.Value) }
            : style;
}

internal sealed class ReflectionPartReader : DrawingPartReader
{
    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style) =>
        context.Effects?.GetFirstChild<A.Reflection>() is { } reflection
            ? style with
            {
                Reflection = new ShapeReflection
                {
                    Enabled = true,
                    StartOpacity = (reflection.StartOpacity?.Value ?? 100000) / 100000.0,
                    EndOpacity = (reflection.EndAlpha?.Value ?? 0) / 100000.0,
                    EndPosition = (reflection.EndPosition?.Value ?? 100000) / 100000.0,
                    Distance = new Emu(reflection.Distance?.Value ?? 0).ToTwips(),
                    Blur = new Emu(reflection.BlurRadius?.Value ?? 0).ToTwips(),
                },
            }
            : style;
}

internal sealed class GlowPartReader : DrawingPartReader
{
    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style)
    {
        if (context.Effects?.GetFirstChild<A.Glow>() is not { } glow) return style;

        var colour = context.Colours.Colour(glow);
        return style with
        {
            Glow = ShapeGlow.Default with
            {
                Enabled = true,
                Radius = new Emu(glow.Radius?.Value ?? 0).ToTwips(),
                ColorHex = context.Colours.HexOf(colour) ?? ShapeGlow.Default.ColorHex,
                Opacity = context.Colours.AlphaOf(colour),
            },
        };
    }
}

internal sealed class SoftEdgePartReader : DrawingPartReader
{
    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style) =>
        style with { SoftEdge = context.Effects?.GetFirstChild<A.SoftEdge>()?.Radius?.Value is { } radius ? new Emu(radius).ToTwips() : Twip.Zero };
}

internal sealed class BevelPartReader : DrawingPartReader
{
    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style) =>
        context.Properties.GetFirstChild<A.Shape3DType>()?.GetFirstChild<A.BevelTop>() is { } bevel
            ? style with
            {
                Bevel = new ShapeBevel
                {
                    Depth = new Emu(bevel.Width?.Value ?? 0).ToTwips(),
                    Style = context.Vocabulary.Bevels.Value(bevel.Preset?.InnerText),
                },
            }
            : style;
}

internal sealed class ExtrusionPartReader : DrawingPartReader
{
    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style) =>
        context.Properties.GetFirstChild<A.Shape3DType>()?.ExtrusionHeight?.Value is { } height and > 0
            ? style with { Extrusion = new ShapeExtrusion { Kind = ExtrusionKind.Extrude, Depth = new Emu(height).ToTwips() } }
            : style;
}

internal sealed class BodyLayoutReader
{
    private readonly DrawingML.DrawingTextLayouts _layouts = new();

    public ShapeTextStyle Read(OpenXmlElement? body, ShapeTextStyle fallback) => fallback with
    {
        Wrap = Attribute(body, "wrap") != "none",
        Autofit = Autofit(body),
        RotationDegrees = _layouts.Rotation(body) ?? 0,
        Layout = _layouts.Read(body) ?? fallback.Layout,
    };

    private string? Attribute(OpenXmlElement? body, string name) => body?.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == name).Value;

    private PulseOffice.Text.Rich.TextAutofit Autofit(OpenXmlElement? body) =>
        body?.ChildElements.Select(child => child.LocalName).FirstOrDefault(name => name is "normAutofit" or "spAutoFit") switch
        {
            "normAutofit" => PulseOffice.Text.Rich.TextAutofit.ShrinkText,
            "spAutoFit" => PulseOffice.Text.Rich.TextAutofit.ResizeShape,
            _ => PulseOffice.Text.Rich.TextAutofit.None,
        };
}

internal sealed class TextPartReader : DrawingPartReader
{
    private const long DefaultInset = 91440;
    private const string DefaultInk = "#000000";

    private readonly BodyLayoutReader _bodies = new();
    private readonly DrawingThemeFonts _fonts = new();
    private readonly AutomaticInkMarker _automatic = new();

    public override ShapeStyle Read(DrawingReadContext context, ShapeStyle style)
    {
        if (context.Body is not { } body) return style;

        var properties = body.GetFirstChild<A.BodyProperties>();
        var paragraph = body.GetFirstChild<A.Paragraph>();
        var run = paragraph?.GetFirstChild<A.Run>()?.GetFirstChild<A.RunProperties>();
        var fallback = ShapeTextStyle.Default;
        var reference = context.Properties.Parent?.ChildElements.FirstOrDefault(child => child.LocalName == "style")?.ChildElements.FirstOrDefault(child => child.LocalName == "fontRef");
        var styled = context.Properties.Parent?.ChildElements.Any(child => child.LocalName == "style") == true;
        var referenced = reference is null ? null : context.Colours.HexOf(context.Colours.Colour(reference));
        var ink = run?.GetFirstChild<A.SolidFill>()?.GetFirstChild<A.RgbColorModelHex>();
        var typeface = run?.GetFirstChild<A.LatinFont>()?.Typeface?.Value;

        return style with
        {
            Text = _bodies.Read(properties, fallback) with
            {
                Family = _fonts.Resolve(typeface, context.Properties, reference) ?? fallback.Family,
                Size = (run?.FontSize?.Value ?? 1100) / 100.0,
                Bold = run?.Bold?.Value ?? false,
                Italic = run?.Italic?.Value ?? false,
                Underline = run?.Underline?.InnerText is not null and not "none",
                Language = run?.Language?.Value is { Length: > 0 } language ? language : null,
                ColorHex = context.Colours.Hex(ink) ?? referenced ?? (styled || _automatic.Carries(run) ? fallback.ColorHex : DefaultInk),
                Theme = context.Colours.Theme(ink) ?? (ink is null && reference is not null && referenced is not null ? context.Colours.Theme(context.Colours.Colour(reference)) : null),
                AutomaticColor = run?.GetFirstChild<A.SolidFill>() is null && (_automatic.Carries(run) || referenced is null && styled),
                Inset = new Emu(properties?.LeftInset?.Value ?? DefaultInset).ToTwips(),
                Vertical = properties?.Anchor?.InnerText is { } anchor ? context.Vocabulary.Anchors.Value(anchor) : TextVerticalPlacement.Top,
                Horizontal = paragraph?.GetFirstChild<A.ParagraphProperties>()?.Alignment?.InnerText is { } alignment
                    ? context.Vocabulary.Alignments.Value(alignment)
                    : TextHorizontalPlacement.Left,
            },
        };
    }
}

internal sealed class DrawingStyleReader(DrawingVocabulary vocabulary)
{
    private readonly DrawingColourReader _colours = new();
    private readonly IReadOnlyList<DrawingPartReader> _parts =
    [
        new FillPartReader(), new LinePartReader(), new ShadowPartReader(), new InnerShadowPartReader(), new ReflectionPartReader(), new GlowPartReader(),
        new BevelPartReader(), new ExtrusionPartReader(), new SoftEdgePartReader(), new TextPartReader(),
    ];

    public ShapeStyle Read(OpenXmlCompositeElement? properties, OpenXmlCompositeElement? body)
    {
        if (properties is null) return ShapeStyle.Default;

        var context = new DrawingReadContext(properties, body, vocabulary, _colours);
        return _parts.Aggregate(new ShapeStyle(), (style, part) => part.Read(context, style));
    }
}
