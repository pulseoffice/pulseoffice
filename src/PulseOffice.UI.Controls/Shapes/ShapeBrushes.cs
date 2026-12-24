using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.UI.Controls.Shapes;

public interface IShapeBrushes
{
    IBrush? Fill(ShapeFill fill, Rect bounds, double pixelsPerPoint = 1);

    Pen? Stroke(ShapeLine line);

    Color Colour(string? hex, Color fallback);

    Color? Average(ShapeBitmap bitmap);

    ShapeSurroundings Behind(ShapeFill fill, ShapeSurroundings backdrop);
}

public sealed class ShapeBrushes(PulseOffice.UI.Controls.Objects.IBitmapPixels pixels, IDrawingPatternBits patterns, DrawingPatternPresets presets) : IShapeBrushes
{
    private static readonly Color HatchInk = Colors.SteelBlue;

    private static readonly Color HatchPaper = Colors.White;

    private const int PatternPixelsPerCell = 4;

    private const double PatternCellPoints = 0.75;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string Preset, Color Ink, Color Paper), Avalonia.Media.Imaging.Bitmap> _patterns = new();

    public ShapeBrushes() : this(new PulseOffice.UI.Controls.Objects.BitmapPixels()) { }

    public ShapeBrushes(PulseOffice.UI.Controls.Objects.IBitmapPixels pixels) : this(pixels, new DrawingPatternBits(), new DrawingPatternPresets()) { }

    public Color Colour(string? hex, Color fallback) =>
        hex is not null && Color.TryParse(hex, out var colour) ? colour : fallback;

    public IBrush? Fill(ShapeFill fill, Rect bounds, double pixelsPerPoint = 1)
    {
        ArgumentNullException.ThrowIfNull(fill);

        if (!fill.IsVisible) return null;

        return fill.Kind switch
        {
            ShapeFillKind.Gradient => Gradient(fill.Gradient, fill.Opacity),
            ShapeFillKind.Hatch => Hatch(fill.Hatch, fill.Opacity, pixelsPerPoint > 0 ? pixelsPerPoint : 1),
            ShapeFillKind.Bitmap when fill.Bitmap is { } bitmap => Picture(bitmap, fill.Opacity, bounds),
            _ => new SolidColorBrush(Colour(fill.ColorHex, Colors.SteelBlue), fill.Opacity),
        };
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], Avalonia.Media.Imaging.Bitmap?> _pictures = [];

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], StrongBox<Color?>> _averages = [];

    public Color? Average(ShapeBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        return _averages.GetValue(bitmap.Data, data => new StrongBox<Color?>(Averaged(data))).Value;
    }

    public ShapeSurroundings Behind(ShapeFill fill, ShapeSurroundings backdrop)
    {
        ArgumentNullException.ThrowIfNull(fill);
        if (fill is not { Kind: ShapeFillKind.Bitmap, Bitmap: { } bitmap } || !fill.IsVisible || Average(bitmap) is not { } average) return backdrop;
        var under = Colour(backdrop.Hex, Colors.White);
        var opacity = Math.Clamp(fill.Opacity, 0, 1);
        byte Mix(byte over, byte below) => (byte)Math.Round(over * opacity + below * (1 - opacity));
        return new ShapeSurroundings(Color.FromRgb(Mix(average.R, under.R), Mix(average.G, under.G), Mix(average.B, under.B))) { Language = backdrop.Language, Painted = backdrop.Painted };
    }

    private Color? Averaged(byte[] data)
    {
        if (_pictures.GetValue(data, pixels.Decode) is not { } source) return null;
        Color? found = null;
        pixels.Edit(source, image =>
        {
            double blue = 0, green = 0, red = 0, weight = 0;
            for (var index = 0; index + 3 < image.Pixels.Length; index += 4)
            {
                blue += image.Pixels[index];
                green += image.Pixels[index + 1];
                red += image.Pixels[index + 2];
                weight += image.Pixels[index + 3] / 255.0;
            }
            if (weight > 0) found = Color.FromRgb((byte)(red / weight), (byte)(green / weight), (byte)(blue / weight));
        }).Dispose();
        return found;
    }

    private readonly PulseOffice.Drawing.Assets.ImageHeader _header = new();


    private IBrush? Picture(ShapeBitmap bitmap, double opacity, Rect bounds)
    {
        var source = _pictures.GetValue(bitmap.Data, pixels.Decode);
        if (source is null) return null;
        var shown = bitmap.IsCropped
            ? new RelativeRect(bitmap.CropLeft, bitmap.CropTop, Math.Max(0.001, 1 - bitmap.CropLeft - bitmap.CropRight), Math.Max(0.001, 1 - bitmap.CropTop - bitmap.CropBottom), RelativeUnit.Relative)
            : RelativeRect.Fill;
        if (!bitmap.Tiled) return new ImageBrush(source) { Stretch = Stretch.Fill, Opacity = opacity, SourceRect = shown };

        var natural = _header.NaturalTwips(bitmap.Data);
        var width = bitmap.TileWidthRatio > 0 ? bitmap.TileWidthRatio * bounds.Width
            : bitmap.TileWidth.Value > 0 ? bitmap.TileWidth.ToPoints() : natural is { } size ? size.Width / ((double)PulseOffice.Foundation.Units.Twip.PerPoint) : source.Size.Width;
        var height = bitmap.TileHeightRatio > 0 ? bitmap.TileHeightRatio * bounds.Height
            : bitmap.TileHeight.Value > 0 ? bitmap.TileHeight.ToPoints() : natural is { } tall ? tall.Height / ((double)PulseOffice.Foundation.Units.Twip.PerPoint) : source.Size.Height;
        if (!bitmap.HasChosenTileSize)
        {
            width *= bitmap.TileScaleX;
            height *= bitmap.TileScaleY;
        }
        var (originX, originY) = Origin(bitmap.TileAlignment, bounds, width, height);
        var tile = new Rect(originX + bitmap.TileOffsetX.ToPoints(), originY + bitmap.TileOffsetY.ToPoints(), Math.Max(1, Math.Abs(width)), Math.Max(1, Math.Abs(height)));
        return Tiled(bitmap, source, shown, tile, bounds.Size, opacity);
    }

    private const double TiledPixelsPerPoint = 2;

    private const int LargestTiledSide = 2048;

    private const int TiledSizesKept = 8;

    private sealed record TileRun(int Pixels, int Count, double Start, double Length, bool Mirrored)
    {
        public int Whole => Pixels * (Mirrored ? 2 : 1) * Count;

        public int Source(int position) => Mirrored && position / Pixels % 2 == 1 ? Pixels - 1 - position % Pixels : position % Pixels;
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], System.Collections.Concurrent.ConcurrentDictionary<(RelativeRect Shown, int Width, int Columns, bool Across, int Height, int Rows, bool Down), Avalonia.Media.Imaging.Bitmap>> _tiled = [];

    private TileRun Run(double start, double side, double covered, bool mirrored)
    {
        var block = side * (mirrored ? 2 : 1);
        var pixels = Math.Clamp((int)Math.Round(side * TiledPixelsPerPoint), 1, LargestTiledSide / 2);
        var first = Math.Floor(-start / block);
        var count = Math.Clamp((int)Math.Min(Math.Ceiling((covered - start) / block) - first, LargestTiledSide), 1, Math.Max(1, LargestTiledSide / (pixels * (mirrored ? 2 : 1))));
        return new TileRun(pixels, count, start + first * block, count * block, mirrored);
    }

    private ImageBrush Tiled(ShapeBitmap bitmap, Avalonia.Media.Imaging.Bitmap source, RelativeRect shown, Rect tile, Size covered, double opacity)
    {
        var columns = Run(tile.X, tile.Width, covered.Width, bitmap.TileFlip is "x" or "xy");
        var rows = Run(tile.Y, tile.Height, covered.Height, bitmap.TileFlip is "y" or "xy");
        var sheets = _tiled.GetOrCreateValue(bitmap.Data);
        if (sheets.Count > TiledSizesKept) sheets.Clear();
        var sheet = sheets.GetOrAdd((shown, columns.Pixels, columns.Count, columns.Mirrored, rows.Pixels, rows.Count, rows.Mirrored), _ => TileSheet(source, shown, columns, rows));
        return new ImageBrush(sheet)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.Tile,
            DestinationRect = new RelativeRect(0, 0, columns.Length, rows.Length, RelativeUnit.Absolute),
            Transform = new TranslateTransform(columns.Start, rows.Start),
            TransformOrigin = RelativePoint.TopLeft,
            Opacity = opacity,
        };
    }

    private Avalonia.Media.Imaging.Bitmap TileSheet(Avalonia.Media.Imaging.Bitmap source, RelativeRect shown, TileRun columns, TileRun rows)
    {
        using var cell = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(columns.Pixels, rows.Pixels), new Vector(96, 96));
        using (var context = cell.CreateDrawingContext())
            context.DrawImage(source, shown.ToPixels(source.Size), new Rect(0, 0, columns.Pixels, rows.Pixels));
        var tile = pixels.Read(cell);
        var sheet = new byte[columns.Whole * rows.Whole * BytesPerPixel];
        for (var y = 0; y < rows.Whole; y++)
        {
            var line = rows.Source(y) * columns.Pixels;
            for (var x = 0; x < columns.Whole; x++)
                tile.Pixels.AsSpan((line + columns.Source(x)) * BytesPerPixel, BytesPerPixel).CopyTo(sheet.AsSpan((y * columns.Whole + x) * BytesPerPixel));
        }
        return pixels.Create(new PulseOffice.Drawing.Assets.Filters.BgraImage(sheet, columns.Whole, rows.Whole));
    }

    private const int BytesPerPixel = 4;

    private (double X, double Y) Origin(string? alignment, Rect bounds, double width, double height)
    {
        var x = alignment switch
        {
            "t" or "ctr" or "b" => (bounds.Width - width) / 2,
            "tr" or "r" or "br" => bounds.Width - width,
            _ => 0,
        };
        var y = alignment switch
        {
            "l" or "ctr" or "r" => (bounds.Height - height) / 2,
            "bl" or "b" or "br" => bounds.Height - height,
            _ => 0,
        };
        return (x, y);
    }

    private Color Faded(Color colour, double opacity) =>
        opacity >= 0.9995 ? colour : Color.FromArgb((byte)Math.Round(colour.A * Math.Clamp(opacity, 0, 1)), colour.R, colour.G, colour.B);

    private IBrush Gradient(ShapeGradient gradient, double opacity)
    {
        var stops = new GradientStops();

        foreach (var stop in Spread(gradient))
            stops.Add(new Avalonia.Media.GradientStop(
                Faded(Colour(stop.ColorHex, Colors.SteelBlue), stop.Opacity), Math.Clamp(stop.Position, 0, 1)));

        if (gradient.Kind is GradientKind.Radial or GradientKind.Elliptical)
            return new RadialGradientBrush
            {
                GradientStops = stops,
                Opacity = opacity,
                Center = new RelativePoint(gradient.CentreX, gradient.CentreY, RelativeUnit.Relative),
                GradientOrigin = new RelativePoint(gradient.CentreX, gradient.CentreY, RelativeUnit.Relative),
                RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative),
                RadiusY = new RelativeScalar(
                    gradient.Kind is GradientKind.Elliptical ? 0.5 : 0.75, RelativeUnit.Relative),
            };

        var radians = gradient.AngleDegrees * Math.PI / 180;

        var dx = Math.Cos(radians) / 2;
        var dy = Math.Sin(radians) / 2;

        return new LinearGradientBrush
        {
            GradientStops = stops,
            Opacity = opacity,
            StartPoint = new RelativePoint(0.5 - dx, 0.5 - dy, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5 + dx, 0.5 + dy, RelativeUnit.Relative),
        };
    }

    private IEnumerable<PulseOffice.Drawing.Shapes.GradientStop> Spread(ShapeGradient gradient)
    {
        var border = Math.Clamp(gradient.Border, 0, 1);
        var bordered = Ordered(gradient).Select(stop => stop with { Position = border + stop.Position * (1 - border) }).ToList();
        if (gradient.Kind is not GradientKind.Axial) return bordered;

        return bordered.Select(stop => stop with { Position = stop.Position / 2 })
            .Concat(bordered.AsEnumerable().Reverse().Select(stop => stop with { Position = 1 - stop.Position / 2 }));
    }

    private static IReadOnlyList<PulseOffice.Drawing.Shapes.GradientStop> Ordered(ShapeGradient gradient)
    {
        if (gradient.Stops.Count >= 2) return [.. gradient.Stops.OrderBy(stop => stop.Position)];

        return
        [
            new PulseOffice.Drawing.Shapes.GradientStop(gradient.StartHex, 0),
            new PulseOffice.Drawing.Shapes.GradientStop(gradient.EndHex, 1),
        ];
    }

    private IBrush Hatch(ShapeHatch hatch, double opacity, double pixelsPerPoint)
    {
        if (presets.Kept(hatch) is { } preset && patterns.Rows(preset.Token) is { } rows)
            return PatternCellPoints * pixelsPerPoint < SmallestCellPixels ? Averaged(hatch, InkShare(rows), opacity) : Pattern(hatch, rows, opacity);

        var distance = Math.Max(2, hatch.Distance.ToPoints());
        if (distance * pixelsPerPoint < SmallestLinePitchPixels) return Averaged(hatch, Math.Min(1, LinesOf(hatch.Kind) / distance), opacity);
        var colour = new ImmutableSolidColorBrush(Colour(hatch.ColorHex, HatchInk));

        var lines = new GeometryGroup();

        void Line(double angle)
        {
            var radians = angle * Math.PI / 180;

            var dx = Math.Cos(radians) * distance;
            var dy = Math.Sin(radians) * distance;

            var shifts = Math.Abs(dx) < 1e-9 || Math.Abs(dy) < 1e-9 ? [0.0] : new[] { -distance, 0, distance };
            foreach (var shift in shifts)
                lines.Children.Add(new LineGeometry(
                    new Point(distance / 2 - dx + shift, distance / 2 - dy),
                    new Point(distance / 2 + dx + shift, distance / 2 + dy)));
        }

        Line(hatch.AngleDegrees);
        if (hatch.Kind is not HatchKind.Single) Line(hatch.AngleDegrees + 90);
        if (hatch.Kind is HatchKind.Triple) Line(hatch.AngleDegrees + 45);

        var drawing = new DrawingGroup();

        if (hatch.BackgroundHex is { } background)
            drawing.Children.Add(new GeometryDrawing
            {
                Geometry = new RectangleGeometry(new Rect(0, 0, distance, distance)),
                Brush = new ImmutableSolidColorBrush(Colour(background, HatchPaper)),
            });

        drawing.Children.Add(new GeometryDrawing
        {
            Geometry = lines,
            Pen = new Pen(colour, 1),
        });

        return new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            SourceRect = new RelativeRect(0, 0, distance, distance, RelativeUnit.Absolute),
            DestinationRect = new RelativeRect(0, 0, distance, distance, RelativeUnit.Absolute),
            Opacity = opacity,
        };
    }

    private const double SmallestCellPixels = 0.6;

    private const double SmallestLinePitchPixels = 2.5;

    private double InkShare(IReadOnlyList<byte> rows) =>
        Enumerable.Range(0, DrawingPatternBits.Size * DrawingPatternBits.Size).Count(cell => patterns.IsSet(rows, cell % DrawingPatternBits.Size, cell / DrawingPatternBits.Size))
        / (double)(DrawingPatternBits.Size * DrawingPatternBits.Size);

    private int LinesOf(HatchKind kind) => kind switch
    {
        HatchKind.Single => 1,
        HatchKind.Double => 2,
        _ => 3,
    };

    private IBrush Averaged(ShapeHatch hatch, double share, double opacity)
    {
        var ink = Colour(hatch.ColorHex, HatchInk);
        if (hatch.BackgroundHex is not { } background) return new SolidColorBrush(ink, opacity * share);
        var paper = Colour(background, HatchPaper);
        byte Mix(byte over, byte below) => (byte)Math.Round(over * share + below * (1 - share));
        return new SolidColorBrush(new Color(Mix(ink.A, paper.A), Mix(ink.R, paper.R), Mix(ink.G, paper.G), Mix(ink.B, paper.B)), opacity);
    }

    private ImageBrush Pattern(ShapeHatch hatch, IReadOnlyList<byte> rows, double opacity)
    {
        var ink = Colour(hatch.ColorHex, HatchInk);
        var paper = hatch.BackgroundHex is { } background ? Colour(background, HatchPaper) : Colors.Transparent;
        var key = (hatch.Preset!, ink, paper);
        var tile = _patterns.GetOrAdd(key, _ => PatternTile(rows, ink, paper));
        var side = DrawingPatternBits.Size * PatternCellPoints;
        return new ImageBrush(tile)
        {
            TileMode = TileMode.Tile,
            Stretch = Stretch.Fill,
            DestinationRect = new RelativeRect(0, 0, side, side, RelativeUnit.Absolute),
            Opacity = opacity,
        };
    }

    private Avalonia.Media.Imaging.Bitmap PatternTile(IReadOnlyList<byte> rows, Color ink, Color paper)
    {
        var side = DrawingPatternBits.Size * PatternPixelsPerCell;
        var data = new byte[side * side * 4];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                var colour = patterns.IsSet(rows, x / PatternPixelsPerCell, y / PatternPixelsPerCell) ? ink : paper;
                var offset = (y * side + x) * 4;
                var alpha = colour.A / 255.0;
                data[offset] = (byte)Math.Round(colour.B * alpha);
                data[offset + 1] = (byte)Math.Round(colour.G * alpha);
                data[offset + 2] = (byte)Math.Round(colour.R * alpha);
                data[offset + 3] = colour.A;
            }
        return pixels.Create(new PulseOffice.Drawing.Assets.Filters.BgraImage(data, side, side));
    }

    public Pen? Stroke(ShapeLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (!line.IsVisible) return null;

        return new Pen(
            new SolidColorBrush(Colour(line.ColorHex, Colors.Black), line.Opacity),
            Math.Max(0.5, line.Width.ToPoints()))
        {
            DashStyle = line.CustomDash is { } custom && line.Dash is not ShapeStrokeStyle.Solid and not ShapeStrokeStyle.None
                ? new DashStyle(custom.InLineWidths(Math.Max(1, line.Width.Value)), 0)
                : Dashes(line.Dash),
            LineCap = line.Cap switch
            {
                LineCapStyle.Round => PenLineCap.Round,
                LineCapStyle.Square => PenLineCap.Square,
                _ => PenLineCap.Flat,
            },
            LineJoin = line.Join switch
            {
                LineJoinStyle.Miter => PenLineJoin.Miter,
                LineJoinStyle.Bevel => PenLineJoin.Bevel,
                _ => PenLineJoin.Round,
            },
        };
    }

    private static DashStyle? Dashes(ShapeStrokeStyle dash) => dash switch
    {
        ShapeStrokeStyle.Dashed => new DashStyle([2, 2], 0),
        ShapeStrokeStyle.Dotted => new DashStyle([0.5, 2], 0),
        ShapeStrokeStyle.DashDot => new DashStyle([4, 2, 1, 2], 0),
        ShapeStrokeStyle.DashDotDot => new DashStyle([4, 2, 1, 2, 1, 2], 0),
        ShapeStrokeStyle.LongDash => new DashStyle([8, 3], 0),
        _ => null,
    };
}
