using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using AvaloniaDrawing = Avalonia.Media.Drawing;

namespace PulseOffice.UI.Controls.Printing;

public interface IDrawingReplay
{
    DrawingParts Split(AvaloniaDrawing drawing);
}

public sealed class DrawingParts(IReadOnlyList<DrawingPart> parts)
{
    public bool IsEmpty => parts.Count == 0;

    public bool HasPictures => parts.Any(part => part is PicturedPart);

    public void Paint(IPageCanvas canvas, Action<AvaloniaDrawing, Rect> picture)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(picture);
        foreach (var part in parts)
            if (part is PicturedPart pictured) picture(pictured.Drawing, pictured.Ink);
            else if (part is VectorPart vector) vector.Paint(canvas);
    }
}

public abstract record DrawingPart(Rect Ink);

public sealed record VectorPart(Action<IPageCanvas> Paint, Rect Ink) : DrawingPart(Ink);

public sealed record PicturedPart(AvaloniaDrawing Drawing, Rect Ink) : DrawingPart(Ink);

public sealed class DrawingReplay(IPageImageCapture images, IGeometryReplay geometries, IDrawingInk ink) : IDrawingReplay
{
    public DrawingReplay() : this(new PageImageCapture(), new GeometryReplay(), new DrawingInk())
    {
    }

    public DrawingReplay(IPageImageCapture images) : this(images, new GeometryReplay(), new DrawingInk())
    {
    }

    public DrawingParts Split(AvaloniaDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var ordered = Affected(drawing);
        var sheet = new Sheet(ordered, false);
        Strip(drawing, new Place(Matrix.Identity, 1, null, false, []), sheet);
        if (!ordered && sheet.Kept.Count > 0 && sheet.Kept.All(OnlyImages))
        {
            sheet = new Sheet(ordered, true);
            Strip(drawing, new Place(Matrix.Identity, 1, null, false, []), sheet);
        }
        return new DrawingParts([.. sheet.Parts()]);
    }

    private sealed record Place(Matrix Transform, double Opacity, Rect? Clip, bool Shaped, IReadOnlyList<DrawingGroup> Shells)
    {
        public Rect Seen(Rect local)
        {
            var area = local.TransformToAABB(Transform);
            return Clip is { } clip ? area.Intersect(clip) : area;
        }

        public AvaloniaDrawing Wrap(AvaloniaDrawing drawing) => Shells.Reverse().Aggregate(drawing, (inner, shell) => new DrawingGroup
        {
            Transform = shell.Transform,
            Opacity = shell.Opacity,
            ClipGeometry = shell.ClipGeometry,
            Children = new DrawingCollection([inner]),
        });
    }

    private sealed class Sheet(bool ordered, bool extractImages)
    {
        private readonly List<Layer> _layers = [];

        private sealed class Layer
        {
            public VectorPart? Vector { get; init; }

            public List<AvaloniaDrawing> Pictures { get; } = [];

            public Rect Ink { get; set; }
        }

        public bool ExtractImages => extractImages;

        public List<AvaloniaDrawing> Kept { get; } = [];

        public void Add(Action<IPageCanvas> paint, Rect ink) => _layers.Add(new Layer { Vector = new VectorPart(paint, ink), Ink = ink });

        public void Keep(AvaloniaDrawing drawing, AvaloniaDrawing leaf, Rect ink)
        {
            Kept.Add(leaf);
            var home = _layers.FindLastIndex(layer => layer.Vector is null);
            if (home < 0 && !ordered)
            {
                _layers.Insert(0, new Layer());
                home = 0;
            }
            if (home < 0 || ordered && _layers.Skip(home + 1).Any(layer => layer.Ink.Intersects(ink)))
            {
                _layers.Add(new Layer());
                home = _layers.Count - 1;
            }
            var target = _layers[home];
            target.Ink = target.Pictures.Count == 0 ? ink : target.Ink.Union(ink);
            target.Pictures.Add(drawing);
        }

        public IEnumerable<DrawingPart> Parts()
        {
            foreach (var layer in _layers)
                if (layer.Vector is { } vector) yield return vector;
                else yield return new PicturedPart(new DrawingGroup { Children = new DrawingCollection(layer.Pictures) }, layer.Ink);
        }
    }

    private bool Affected(AvaloniaDrawing drawing) => drawing is DrawingGroup group && (Blended(group) || group.Children.Any(Affected));

    private bool Blended(DrawingGroup group) => group.OpacityMask is not null || group.Effect is not null;

    private bool OnlyImages(AvaloniaDrawing leaf) => leaf is ImageDrawing { ImageSource: Bitmap };

    private void Strip(AvaloniaDrawing drawing, Place place, Sheet sheet)
    {
        switch (drawing)
        {
            case DrawingGroup group when !Blended(group):
            {
                var inner = group.Transform is { } local ? local.Value * place.Transform : place.Transform;
                var clip = place.Clip;
                var shaped = place.Shaped;
                if (group.ClipGeometry is { } geometry)
                {
                    var area = geometry.Bounds.TransformToAABB(inner);
                    clip = clip is { } outer ? outer.Intersect(area) : area;
                    shaped |= !geometries.IsRectangle(geometry);
                }
                var within = new Place(inner, place.Opacity * group.Opacity, clip, shaped, [.. place.Shells, group]);
                foreach (var child in group.Children) Strip(child, within, sheet);
                return;
            }
            case GlyphRunDrawing { GlyphRun: { } run } text when text.Foreground is null or ISolidColorBrush && Facing(place.Transform):
            {
                var brush = text.Foreground as ISolidColorBrush;
                sheet.Add(canvas => PaintGlyphs(Clipped(canvas, place.Clip), run, brush, place.Transform, place.Opacity), place.Seen(text.GetBounds()));
                return;
            }
            case GeometryDrawing shape when !place.Shaped && geometries.Replay(shape, place.Transform, place.Opacity) is { } paint:
            {
                sheet.Add(canvas => paint(Clipped(canvas, place.Clip)), place.Seen(shape.GetBounds()));
                return;
            }
            case ImageDrawing { ImageSource: Bitmap bitmap } picture when sheet.ExtractImages && !place.Shaped && Upright(place.Transform):
            {
                var area = picture.Rect.TransformToAABB(place.Transform);
                sheet.Add(canvas => PaintImage(Clipped(canvas, place.Clip), bitmap, area, place.Opacity), place.Seen(picture.Rect));
                return;
            }
            default:
                sheet.Keep(place.Wrap(drawing), drawing, place.Seen(ink.Of(drawing)));
                return;
        }
    }

    private bool Facing(Matrix transform) => transform.M11 * transform.M22 - transform.M12 * transform.M21 > 0;

    private IPageCanvas Clipped(IPageCanvas canvas, Rect? clip) => clip is { } area ? new ClippedPageCanvas(canvas, Twips(area)) : canvas;

    private readonly ClusterAdvances _advances = new();

    private bool Upright(Matrix transform) => Math.Abs(transform.M12) < 1e-9 && Math.Abs(transform.M21) < 1e-9 && transform.M11 > 0 && transform.M22 > 0;

    private PrintColor Colour(Color colour) => new(colour.R, colour.G, colour.B);

    private void PaintGlyphs(IPageCanvas canvas, GlyphRun run, ISolidColorBrush? brush, Matrix transform, double opacity)
    {
        var colour = brush?.Color ?? Colors.Black;
        if (colour.A * (brush?.Opacity ?? 1) * opacity < 8) return;

        var text = run.Characters.ToString();
        if (text.Length == 0 || run.GlyphInfos.Count == 0) return;

        var horizontal = Math.Sqrt(transform.M11 * transform.M11 + transform.M12 * transform.M12);
        var vertical = Math.Sqrt(transform.M21 * transform.M21 + transform.M22 * transform.M22);
        var first = run.GlyphInfos.Min(glyph => glyph.GlyphCluster);
        var advances = _advances.Spread(text, [.. run.GlyphInfos.Select(glyph => (glyph.GlyphCluster - first, glyph.GlyphAdvance * horizontal))]);

        var origin = run.BaselineOrigin.Transform(transform);
        var typeface = run.GlyphTypeface;
        var font = new PrintFont(typeface.TypographicFamilyName is { Length: > 0 } typographic ? typographic : typeface.FamilyName, run.FontRenderingEmSize * vertical,
            typeface.Weight >= FontWeight.SemiBold || typeface.PlatformTypeface.Weight >= FontWeight.SemiBold || typeface.FontSimulations.HasFlag(FontSimulations.Bold),
            typeface.Style is not FontStyle.Normal || typeface.PlatformTypeface.Style is not FontStyle.Normal || typeface.FontSimulations.HasFlag(FontSimulations.Oblique));

        canvas.DrawGlyphs(new PrintGlyphRun(text, origin.X, origin.Y, font, Colour(colour), advances)
        {
            HorizontalScale = vertical > 0 ? horizontal / vertical : 1,
            RotationDegrees = -Math.Atan2(transform.M12, transform.M11) * 180 / Math.PI,
            RightToLeft = !run.IsLeftToRight,
        });
    }

    private void PaintImage(IPageCanvas canvas, Bitmap bitmap, Rect area, double opacity)
    {
        if (area.Width <= 0 || area.Height <= 0) return;
        if (images.Capture(bitmap, opacity) is { } image) canvas.DrawImage(image, Twips(area));
    }

    private DocumentRect Twips(Rect rect) => new(
        Twip.FromPoints(rect.X), Twip.FromPoints(rect.Y), Twip.FromPoints(Math.Max(0, rect.Width)), Twip.FromPoints(Math.Max(0, rect.Height)));
}

public interface IPageImageCapture
{
    PageImage? Capture(IImage image, double opacity = 1, int maxSide = 2400);

    PageImage FromBitmap(Bitmap bitmap);
}

public sealed class PageImageCapture(PulseOffice.UI.Controls.Objects.IBitmapPixels pixels) : IPageImageCapture
{
    public PageImageCapture() : this(new PulseOffice.UI.Controls.Objects.BitmapPixels())
    {
    }

    public PageImage? Capture(IImage image, double opacity = 1, int maxSide = 2400)
    {
        ArgumentNullException.ThrowIfNull(image);
        var size = image is Bitmap bitmap ? new Size(bitmap.PixelSize.Width, bitmap.PixelSize.Height) : image.Size;
        if (size.Width < 1 || size.Height < 1) return null;

        var factor = Math.Min(1, maxSide / Math.Max(size.Width, size.Height));
        var width = Math.Max(1, (int)Math.Round(size.Width * factor));
        var height = Math.Max(1, (int)Math.Round(size.Height * factor));

        using var target = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        using (var context = target.CreateDrawingContext())
        using (context.PushOpacity(Math.Clamp(opacity, 0, 1)))
            context.DrawImage(image, new Rect(0, 0, width, height));

        return FromBitmap(target);
    }

    public PageImage FromBitmap(Bitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var image = pixels.Read(bitmap);
        var (width, height, bgra) = (image.Width, image.Height, image.Pixels);

        var rgb = new byte[width * height * 3];
        var alpha = new byte[width * height];
        var opaque = true;
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            var a = bgra[pixel * 4 + 3];
            alpha[pixel] = a;
            opaque &= a == 255;
            for (var channel = 0; channel < 3; channel++)
            {
                var premultiplied = bgra[pixel * 4 + 2 - channel];
                rgb[pixel * 3 + channel] = a == 0 ? (byte)255 : (byte)Math.Min(255, premultiplied * 255 / a);
            }
        }

        return new PageImage(width, height, rgb) { Alpha = opaque ? null : alpha };
    }
}
