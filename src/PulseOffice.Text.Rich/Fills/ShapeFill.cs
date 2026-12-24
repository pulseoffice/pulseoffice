using PulseOffice.Foundation.Units;

namespace PulseOffice.Drawing.Shapes;

public enum ShapeFillKind
{
    None,
    Solid,
    Gradient,
    Hatch,
    Bitmap,
}

public enum GradientKind
{
    Linear,
    Axial,
    Radial,
    Elliptical,
    Square,
    Rectangular,
}

public enum HatchKind
{
    Single,
    Double,
    Triple,
}
public readonly record struct GradientStop(string ColorHex, double Position, double Opacity = 1)
{
    public ThemeColourLink? Theme { get; init; }
}

public sealed record ShapeGradient
{
    public GradientKind Kind { get; init; } = GradientKind.Linear;

    public double AngleDegrees { get; init; } = 90;

    public IReadOnlyList<GradientStop> Stops { get; init; } =
        [new("#2563EB", 0), new("#0F172A", 1)];

    public double CentreX { get; init; } = 0.5;

    public double CentreY { get; init; } = 0.5;

    public double Border { get; init; }

    public bool Scaled { get; init; } = true;

    public bool HasStopOpacity => Stops.Any(stop => stop.Opacity < 0.9995);

    public string StartHex => Stops.Count > 0 ? Stops[0].ColorHex : "#FFFFFF";

    public string EndHex => Stops.Count > 0 ? Stops[^1].ColorHex : "#000000";

    public bool Equals(ShapeGradient? other) =>
        other is not null && Kind == other.Kind && AngleDegrees.Equals(other.AngleDegrees) && Stops.SequenceEqual(other.Stops)
        && CentreX.Equals(other.CentreX) && CentreY.Equals(other.CentreY) && Border.Equals(other.Border) && Scaled == other.Scaled;

    public override int GetHashCode() => HashCode.Combine(Kind, AngleDegrees, Stops.Count, CentreX, CentreY, Border, Scaled);

    public static readonly ShapeGradient Default = new();
}

public sealed record ShapeHatch
{
    public HatchKind Kind { get; init; } = HatchKind.Single;

    public string ColorHex { get; init; } = "#1E3A8A";

    public double AngleDegrees { get; init; } = 45;

    public Twip Distance { get; init; } = Twip.FromPoints(4);

    public string? BackgroundHex { get; init; }

    public string? Preset { get; init; }

    public static readonly ShapeHatch Default = new();
}

public sealed record ShapeBitmap
{
    public required byte[] Data { get; init; }

    public string MediaType { get; init; } = "image/png";

    public bool Tiled { get; init; }

    public Twip TileWidth { get; init; }

    public Twip TileHeight { get; init; }

    public double TileWidthRatio { get; init; }

    public double TileHeightRatio { get; init; }

    public bool HasChosenTileSize => TileWidth.Value > 0 || TileHeight.Value > 0 || TileWidthRatio > 0 || TileHeightRatio > 0;

    public double CropLeft { get; init; }

    public double CropTop { get; init; }

    public double CropRight { get; init; }

    public double CropBottom { get; init; }

    public bool IsCropped => CropLeft != 0 || CropTop != 0 || CropRight != 0 || CropBottom != 0;

    public double TileScaleX { get; init; } = 1;

    public double TileScaleY { get; init; } = 1;

    public Twip TileOffsetX { get; init; }

    public Twip TileOffsetY { get; init; }

    public string? TileAlignment { get; init; }

    public string? TileFlip { get; init; }

    public bool HasTilePlacement =>
        Math.Abs(TileScaleX - 1) > 1e-6 || Math.Abs(TileScaleY - 1) > 1e-6 || TileOffsetX.Value != 0 || TileOffsetY.Value != 0
        || TileAlignment is { Length: > 0 } and not "tl" || TileFlip is { Length: > 0 } and not "none";

    public bool Equals(ShapeBitmap? other) =>
        other is not null && MediaType == other.MediaType && Tiled == other.Tiled && TileWidth == other.TileWidth && TileHeight == other.TileHeight
        && TileWidthRatio.Equals(other.TileWidthRatio) && TileHeightRatio.Equals(other.TileHeightRatio)
        && CropLeft.Equals(other.CropLeft) && CropTop.Equals(other.CropTop) && CropRight.Equals(other.CropRight) && CropBottom.Equals(other.CropBottom)
        && TileScaleX.Equals(other.TileScaleX) && TileScaleY.Equals(other.TileScaleY) && TileOffsetX == other.TileOffsetX && TileOffsetY == other.TileOffsetY
        && TileAlignment == other.TileAlignment && TileFlip == other.TileFlip
        && Data.AsSpan().SequenceEqual(other.Data);

    public override int GetHashCode() => HashCode.Combine(MediaType, Tiled, TileWidth, TileHeight, Data.Length);
}

public sealed record ShapeFill
{
    public ShapeFillKind Kind { get; init; } = ShapeFillKind.Solid;

    public string ColorHex { get; init; } = "#2563EB";

    public ThemeColourLink? Theme { get; init; }

    public double Opacity { get; init; } = 1;

    public ShapeGradient Gradient { get; init; } = ShapeGradient.Default;

    public ShapeHatch Hatch { get; init; } = ShapeHatch.Default;

    public ShapeBitmap? Bitmap { get; init; }

    public bool IsVisible => Kind is not ShapeFillKind.None && Opacity > 0 && (Kind is not ShapeFillKind.Bitmap || Bitmap is not null);

    public uint? SolidArgb => Kind == ShapeFillKind.Solid ? WithOpacity(ColorHex) : null;

    public uint? RepresentativeArgb => Kind switch
    {
        ShapeFillKind.Solid => WithOpacity(ColorHex),
        ShapeFillKind.Gradient => WithOpacity(Gradient.StartHex),
        ShapeFillKind.Hatch => WithOpacity(Hatch.BackgroundHex ?? Hatch.ColorHex),
        _ => null,
    };

    public static ShapeFill FromArgb(uint argb) => argb >> 24 == 0
        ? None
        : new() { ColorHex = $"#{argb & 0xFFFFFF:X6}", Opacity = Math.Round((argb >> 24) / 255.0, 3) };

    private uint? WithOpacity(string hex) =>
        uint.TryParse(hex.TrimStart('#'), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var rgb)
            ? (uint)Math.Round(Math.Clamp(Opacity, 0, 1) * 255) << 24 | (rgb & 0xFFFFFF)
            : null;

    public static readonly ShapeFill Default = new();

    public static readonly ShapeFill None = new() { Kind = ShapeFillKind.None };
}
