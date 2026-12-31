using PulseOffice.Foundation.Units;

namespace PulseOffice.Drawing.Shapes;

public enum ShapeStrokeStyle
{
    None,
    Solid,
    Dashed,
    Dotted,
    DashDot,
    DashDotDot,
    LongDash,
}

public enum LineCapStyle
{
    Flat,
    Round,
    Square,
}

public enum LineJoinStyle
{
    Miter,
    Round,
    Bevel,
}

public enum TextHorizontalPlacement
{
    Left,
    Centre,
    Right,
    Justify,
}

public enum TextVerticalPlacement
{
    Top,
    Middle,
    Bottom,
}

public enum BevelStyle
{
    None,
    Round,
    Angle,
    SoftRound,
    Cross,
    Relaxed,
}


public sealed record ShapeDashPattern
{
    public const int MaximumDots = 255;

    public int Dots1 { get; init; } = 1;

    public double Dots1Length { get; init; } = 1;

    public int Dots2 { get; init; }

    public double Dots2Length { get; init; }

    public double Distance { get; init; } = 1;

    public bool Relative { get; init; } = true;

    public bool Round { get; init; }

    public ShapeStrokeStyle NearestPreset()
    {
        if (Dots2 >= 2) return ShapeStrokeStyle.DashDotDot;
        if (Dots2 == 1) return ShapeStrokeStyle.DashDot;
        var length = Relative ? Dots1Length * Twip.FromPoints(1).Value : Dots1Length;
        return length <= Twip.FromCentimeters(0.1).Value ? ShapeStrokeStyle.Dotted
            : length >= Twip.FromCentimeters(0.5).Value ? ShapeStrokeStyle.LongDash
            : ShapeStrokeStyle.Dashed;
    }

    public IReadOnlyList<double> InLineWidths(double lineWidthTwips)
    {
        var scale = Relative || lineWidthTwips <= 0 ? 1 : 1 / lineWidthTwips;
        var gap = double.IsFinite(Distance * scale) ? Math.Max(Distance * scale, 0.01) : 0.01;
        var pattern = new List<double>();
        for (var index = 0; index < Math.Min(Dots1, MaximumDots); index++) pattern.AddRange([Dot(Dots1Length * scale), gap]);
        for (var index = 0; index < Math.Min(Dots2, MaximumDots); index++) pattern.AddRange([Dot(Dots2Length * scale), gap]);
        return pattern.Count == 0 ? [1, gap] : pattern;
    }

    private static double Dot(double length) => length > 0 && double.IsFinite(length) ? length : 1;
}

public sealed record ShapeLine
{
    public string ColorHex { get; init; } = "#1E3A8A";

    public ThemeColourLink? Theme { get; init; }

    public Twip Width { get; init; } = Twip.FromPoints(1);

    public ShapeStrokeStyle Dash { get; init; } = ShapeStrokeStyle.Solid;

    public ShapeDashPattern? CustomDash { get; init; }

    public double Opacity { get; init; } = 1;

    public LineCapStyle Cap { get; init; } = LineCapStyle.Flat;

    public LineJoinStyle Join { get; init; } = LineJoinStyle.Round;

    public ArrowEnd StartArrow { get; init; } = ArrowEnd.None;

    public ArrowEnd EndArrow { get; init; } = ArrowEnd.None;

    public double ArrowScale { get; init; } = 1;

    public bool IsVisible => Dash is not ShapeStrokeStyle.None && Width.Value > 0 && Opacity > 0;

    public static readonly ShapeLine Default = new();

    public static readonly ShapeLine None = new() { Dash = ShapeStrokeStyle.None };
}

public sealed record ShapeShadow
{
    public bool Enabled { get; init; }

    public string ColorHex { get; init; } = "#0F172A";

    public double Opacity { get; init; } = 0.35;

    public Twip OffsetX { get; init; } = Twip.FromPoints(3);

    public Twip OffsetY { get; init; } = Twip.FromPoints(3);

    public Twip Blur { get; init; } = Twip.FromPoints(4);

    public double ScaleX { get; init; } = 1;

    public double ScaleY { get; init; } = 1;

    public double SkewX { get; init; }

    public double SkewY { get; init; }

    public string? Alignment { get; init; }

    public string? Preset { get; init; }

    public bool IsPerspective => Math.Abs(ScaleX - 1) > 1e-6 || Math.Abs(ScaleY - 1) > 1e-6 || Math.Abs(SkewX) > 1e-6 || Math.Abs(SkewY) > 1e-6;

    public static readonly ShapeShadow Default = new();

    public static readonly ShapeShadow InnerDefault = new() { Opacity = 0.5, Blur = Twip.FromPoints(5), OffsetX = Twip.FromPoints(2.1), OffsetY = Twip.FromPoints(2.1) };
}

public sealed record ShapeReflection
{
    public bool Enabled { get; init; }

    public double StartOpacity { get; init; } = 0.5;

    public double EndOpacity { get; init; }

    public double EndPosition { get; init; } = 0.55;

    public Twip Distance { get; init; }

    public Twip Blur { get; init; } = Twip.FromPoints(0.5);

    public static readonly ShapeReflection Default = new();
}

public sealed record ShapeGlow
{
    public bool Enabled { get; init; }

    public string ColorHex { get; init; } = "#38BDF8";

    public Twip Radius { get; init; } = Twip.FromPoints(6);

    public double Opacity { get; init; } = 0.6;

    public static readonly ShapeGlow Default = new();
}

public enum ExtrusionKind
{
    None,
    Extrude,
    Lathe,
}

public sealed record ShapeExtrusion
{
    public ExtrusionKind Kind { get; init; } = ExtrusionKind.None;

    public Twip Depth { get; init; } = Twip.FromCentimeters(1);

    public bool Enabled => Kind is not ExtrusionKind.None && Depth.Value > 0;

    public static readonly ShapeExtrusion None = new();
}

public sealed record ShapeBevel
{
    public BevelStyle Style { get; init; } = BevelStyle.None;

    public Twip Depth { get; init; } = Twip.FromPoints(4);

    public bool Enabled => Style is not BevelStyle.None;

    public static readonly ShapeBevel Default = new();
}

public sealed record ShapeTextStyle
{
    public string Family { get; init; } = "Helvetica";

    public double Size { get; init; } = 11;

    public bool Bold { get; init; }

    public bool Italic { get; init; }

    public bool Underline { get; init; }

    public string ColorHex { get; init; } = "#FFFFFF";

    public ThemeColourLink? Theme { get; init; }

    public bool AutomaticColor { get; init; }

    public TextHorizontalPlacement Horizontal { get; init; } = TextHorizontalPlacement.Centre;

    public TextVerticalPlacement Vertical { get; init; } = TextVerticalPlacement.Middle;

    public bool Wrap { get; init; } = true;

    public Twip Inset { get; init; } = Twip.FromPoints(4);

    public PulseOffice.Text.Rich.TextAutofit Autofit { get; init; } = PulseOffice.Text.Rich.TextAutofit.None;

    public double RotationDegrees { get; init; }

    public PulseOffice.Text.Rich.TextLayout Layout { get; init; } = PulseOffice.Text.Rich.TextLayout.Default;

    public string? Language { get; init; }

    public static readonly ShapeTextStyle Default = new();
}

public sealed record ShapeStyle
{
    public ShapeFill Fill { get; init; } = ShapeFill.Default;

    public ShapeLine Line { get; init; } = ShapeLine.Default;

    public ShapeShadow Shadow { get; init; } = ShapeShadow.Default;

    public ShapeGlow Glow { get; init; } = ShapeGlow.Default;

    public ShapeShadow InnerShadow { get; init; } = ShapeShadow.InnerDefault;

    public ShapeReflection Reflection { get; init; } = ShapeReflection.Default;

    public ShapeBevel Bevel { get; init; } = ShapeBevel.Default;

    public ShapeExtrusion Extrusion { get; init; } = ShapeExtrusion.None;

    public ShapeTextStyle Text { get; init; } = ShapeTextStyle.Default;

    public Twip SoftEdge { get; init; } = Twip.Zero;

    public ShapeStyle Filled(ShapeFill fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        var uncovers = Fill.IsVisible && !fill.IsVisible && string.Equals(Text.ColorHex, ShapeTextStyle.Default.ColorHex, StringComparison.OrdinalIgnoreCase);
        return this with { Fill = fill, Text = uncovers ? Text with { AutomaticColor = true } : Text };
    }

    public static readonly ShapeStyle Default = new();

    public static readonly ShapeStyle Unfilled = Default with
    {
        Fill = ShapeFill.None,
        Text = ShapeTextStyle.Default with { AutomaticColor = true },
    };
}
