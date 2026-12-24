using DocumentFormat.OpenXml;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using A = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class DrawingColours(IThemeColours themes)
{
    public DrawingColours() : this(new ThemeColours())
    {
    }

    public A.RgbColorModelHex Of(string hex, double opacity)
    {
        var digits = hex.TrimStart('#').PadLeft(6, '0')[^6..].ToUpperInvariant();
        var colour = new A.RgbColorModelHex { Val = digits.All(char.IsAsciiHexDigit) ? digits : "000000" };
        if (opacity < 1) colour.AppendChild(new A.Alpha { Val = (int)Math.Round(Math.Clamp(opacity, 0, 1) * 100000) });
        return colour;
    }

    private const string DrawingSpace = "http://schemas.openxmlformats.org/drawingml/2006/main";

    private readonly SchemeRoles _schemes = new();

    public PulseOffice.Text.Rich.ITextTheme? Theme { get; set; }

    public OpenXmlElement Of(string hex, double opacity, ThemeColourLink? link)
    {
        if (Theme is not { } theme || link is null || !themes.Holds(link, hex, theme)) return Of(hex, opacity);
        var colour = new A.SchemeColor { Val = _schemes.SchemeOf(link.Role) };
        foreach (var modifier in link.Modifiers)
        {
            var change = new OpenXmlUnknownElement("a", modifier.Name, DrawingSpace);
            change.SetAttribute(new OpenXmlAttribute("val", string.Empty, modifier.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            colour.AppendChild(change);
        }
        if (opacity < 1) colour.AppendChild(new A.Alpha { Val = (int)Math.Round(Math.Clamp(opacity, 0, 1) * 100000) });
        return colour;
    }

    public int Angle(double degrees) => (int)Math.Round(((degrees % 360) + 360) % 360 * 60000);
}

internal abstract class FillBuilder(DrawingColours colours)
{
    protected DrawingColours Colours { get; } = colours;

    public abstract bool Builds(ShapeFill fill);

    public abstract OpenXmlElement Build(ShapeFill fill);
}

internal sealed class NoFillBuilder(DrawingColours colours) : FillBuilder(colours)
{
    public override bool Builds(ShapeFill fill) => fill.Kind is ShapeFillKind.None;

    public override OpenXmlElement Build(ShapeFill fill) => new A.NoFill();
}

internal sealed class SolidFillBuilder(DrawingColours colours) : FillBuilder(colours)
{
    public override bool Builds(ShapeFill fill) => fill.Kind is ShapeFillKind.Solid;

    public override OpenXmlElement Build(ShapeFill fill) => new A.SolidFill(Colours.Of(fill.ColorHex, fill.Opacity, fill.Theme));
}

internal abstract class GradientFillBuilder(DrawingColours colours) : FillBuilder(colours)
{
    public override OpenXmlElement Build(ShapeFill fill)
    {
        var stops = new A.GradientStopList();
        foreach (var stop in fill.Gradient.Stops.OrderBy(stop => stop.Position))
            stops.AppendChild(new A.GradientStop(Colours.Of(stop.ColorHex, fill.Opacity * stop.Opacity, stop.Theme))
            {
                Position = (int)Math.Round(Math.Clamp(stop.Position, 0, 1) * 100000),
            });

        var gradient = new A.GradientFill(stops);
        gradient.AppendChild(Shade(fill.Gradient));
        return gradient;
    }

    protected abstract OpenXmlElement Shade(ShapeGradient gradient);
}

internal sealed class LinearGradientBuilder(DrawingColours colours) : GradientFillBuilder(colours)
{
    public override bool Builds(ShapeFill fill) =>
        fill.Kind is ShapeFillKind.Gradient && fill.Gradient.Kind is GradientKind.Linear or GradientKind.Axial;

    protected override OpenXmlElement Shade(ShapeGradient gradient) =>
        new A.LinearGradientFill { Angle = Colours.Angle(gradient.AngleDegrees), Scaled = gradient.Scaled };
}

internal sealed class PathGradientBuilder(DrawingColours colours) : GradientFillBuilder(colours)
{
    public override bool Builds(ShapeFill fill) => fill.Kind is ShapeFillKind.Gradient;

    protected override OpenXmlElement Shade(ShapeGradient gradient) =>
        new A.PathGradientFill(new A.FillToRectangle
        {
            Left = (int)Math.Round(gradient.CentreX * 100000),
            Top = (int)Math.Round(gradient.CentreY * 100000),
            Right = (int)Math.Round((1 - gradient.CentreX) * 100000),
            Bottom = (int)Math.Round((1 - gradient.CentreY) * 100000),
        })
        {
            Path = new A.PathShadeValues(gradient.Kind is GradientKind.Rectangular or GradientKind.Square ? "rect" : "circle"),
        };
}

internal sealed class BitmapFillBuilder(DrawingColours colours, OoxmlPendingImages pending) : FillBuilder(colours)
{
    private readonly HashSet<string> _alignments = ["tl", "t", "tr", "l", "ctr", "r", "bl", "b", "br"];

    private int Share(double value) => (int)Math.Round(value * 100000);

    public override bool Builds(ShapeFill fill) => fill.Kind is ShapeFillKind.Bitmap && fill.Bitmap is not null;

    public override OpenXmlElement Build(ShapeFill fill)
    {
        var bitmap = fill.Bitmap!;
        var blip = pending.Blip(bitmap.Data);
        if (fill.Opacity < 1) blip.PrependChild(new A.AlphaModulationFixed { Amount = (int)Math.Round(Math.Clamp(fill.Opacity, 0, 1) * 100000) });
        var result = new A.BlipFill(blip) { RotateWithShape = true };
        if (bitmap.IsCropped)
            result.AppendChild(new A.SourceRectangle
            {
                Left = Share(bitmap.CropLeft),
                Top = Share(bitmap.CropTop),
                Right = Share(bitmap.CropRight),
                Bottom = Share(bitmap.CropBottom),
            });
        result.AppendChild<OpenXmlElement>(bitmap.Tiled
            ? new A.Tile
            {
                HorizontalOffset = Emu.FromTwips(bitmap.TileOffsetX).Value,
                VerticalOffset = Emu.FromTwips(bitmap.TileOffsetY).Value,
                HorizontalRatio = Share(bitmap.TileScaleX),
                VerticalRatio = Share(bitmap.TileScaleY),
                Flip = new A.TileFlipValues(bitmap.TileFlip is "x" or "y" or "xy" ? bitmap.TileFlip : "none"),
                Alignment = new A.RectangleAlignmentValues(bitmap.TileAlignment is { } alignment && _alignments.Contains(alignment) ? alignment : "tl"),
            }
            : new A.Stretch(new A.FillRectangle()));
        return result;
    }
}

internal sealed class PatternFillBuilder(DrawingColours colours, DrawingVocabulary vocabulary) : FillBuilder(colours)
{
    public override bool Builds(ShapeFill fill) => fill.Kind is ShapeFillKind.Hatch;

    public override OpenXmlElement Build(ShapeFill fill) =>
        new A.PatternFill(
            new A.ForegroundColor(Colours.Of(fill.Hatch.ColorHex, fill.Opacity)),
            new A.BackgroundColor(Colours.Of(fill.Hatch.BackgroundHex ?? "#FFFFFF", fill.Hatch.BackgroundHex is null ? 0 : fill.Opacity)))
        {
            Preset = new A.PresetPatternValues(vocabulary.Patterns.Token(fill.Hatch)),
        };
}

internal abstract class EffectBuilder(DrawingColours colours)
{
    protected DrawingColours Colours { get; } = colours;

    public abstract OpenXmlElement? Build(ShapeStyle style);
}

internal sealed class GlowEffectBuilder(DrawingColours colours) : EffectBuilder(colours)
{
    public override OpenXmlElement? Build(ShapeStyle style) => style.Glow.Enabled
        ? new A.Glow(Colours.Of(style.Glow.ColorHex, style.Glow.Opacity)) { Radius = Emu.FromTwips(style.Glow.Radius).Value }
        : null;
}

internal sealed class ShadowEffectBuilder(DrawingColours colours) : EffectBuilder(colours)
{
    private readonly HashSet<string> _alignments = ["tl", "t", "tr", "l", "ctr", "r", "bl", "b", "br"];
    private readonly HashSet<string> _presets = [.. Enumerable.Range(1, 20).Select(number => $"shdw{number}")];

    public override OpenXmlElement? Build(ShapeStyle style)
    {
        var shadow = style.Shadow;
        if (!shadow.Enabled) return null;

        var (distance, direction) = Polar(shadow);
        if (shadow.Preset is { } preset && _presets.Contains(preset))
            return new A.PresetShadow(Colours.Of(shadow.ColorHex, shadow.Opacity))
            {
                Preset = new A.PresetShadowValues(preset),
                Distance = distance,
                Direction = direction,
            };

        var outer = new A.OuterShadow(Colours.Of(shadow.ColorHex, shadow.Opacity))
        {
            BlurRadius = Emu.FromTwips(shadow.Blur).Value,
            Distance = distance,
            Direction = direction,
            RotateWithShape = false,
        };
        if (shadow.IsPerspective)
        {
            outer.HorizontalRatio = (int)Math.Round(shadow.ScaleX * 100000);
            outer.VerticalRatio = (int)Math.Round(shadow.ScaleY * 100000);
            outer.HorizontalSkew = Skew(shadow.SkewX);
            outer.VerticalSkew = Skew(shadow.SkewY);
        }
        if (shadow.Alignment is { } alignment && _alignments.Contains(alignment)) outer.Alignment = new A.RectangleAlignmentValues(alignment);
        return outer;
    }

    private int Skew(double degrees) => (int)Math.Round(Math.Clamp(degrees, -89.99, 89.99) * 60000);

    public (long Distance, int Direction) Polar(ShapeShadow shadow)
    {
        var distance = Math.Sqrt(Math.Pow(shadow.OffsetX.Value, 2) + Math.Pow(shadow.OffsetY.Value, 2));
        var direction = Math.Atan2(shadow.OffsetY.Value, shadow.OffsetX.Value) * 180 / Math.PI;
        return (Emu.FromTwips(new Twip((int)Math.Round(distance))).Value, Colours.Angle(direction));
    }
}

internal sealed class InnerShadowEffectBuilder(DrawingColours colours) : EffectBuilder(colours)
{
    private readonly ShadowEffectBuilder _outer = new(colours);

    public override OpenXmlElement? Build(ShapeStyle style)
    {
        var shadow = style.InnerShadow;
        if (!shadow.Enabled) return null;
        var (distance, direction) = _outer.Polar(shadow);
        return new A.InnerShadow(Colours.Of(shadow.ColorHex, shadow.Opacity))
        {
            BlurRadius = Emu.FromTwips(shadow.Blur).Value,
            Distance = distance,
            Direction = direction,
        };
    }
}

internal sealed class ReflectionEffectBuilder(DrawingColours colours) : EffectBuilder(colours)
{
    public override OpenXmlElement? Build(ShapeStyle style)
    {
        var reflection = style.Reflection;
        if (!reflection.Enabled) return null;
        return new A.Reflection
        {
            BlurRadius = Emu.FromTwips(reflection.Blur).Value,
            StartOpacity = (int)Math.Round(Math.Clamp(reflection.StartOpacity, 0, 1) * 100000),
            StartPosition = 0,
            EndAlpha = (int)Math.Round(Math.Clamp(reflection.EndOpacity, 0, 1) * 100000),
            EndPosition = (int)Math.Round(Math.Clamp(reflection.EndPosition, 0, 1) * 100000),
            Distance = Emu.FromTwips(reflection.Distance).Value,
            Direction = 5400000,
            VerticalRatio = -100000,
            Alignment = A.RectangleAlignmentValues.BottomLeft,
            RotateWithShape = false,
        };
    }
}

internal sealed class SoftEdgeEffectBuilder(DrawingColours colours) : EffectBuilder(colours)
{
    public override OpenXmlElement? Build(ShapeStyle style) =>
        style.SoftEdge.Value > 0 ? new A.SoftEdge { Radius = Emu.FromTwips(style.SoftEdge).Value } : null;
}
