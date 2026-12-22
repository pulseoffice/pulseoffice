using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Embedding;

namespace PulseOffice.Documents.UI.Rendering;

public sealed record ObjectTransform(double RotationDegrees, bool FlipHorizontal = false, bool FlipVertical = false)
{
    public bool Flipped => FlipHorizontal || FlipVertical;

    public Matrix Around(Rect rect) =>
        Matrix.CreateTranslation(-rect.Center.X, -rect.Center.Y)
        * Matrix.CreateScale(FlipHorizontal ? -1 : 1, FlipVertical ? -1 : 1)
        * Matrix.CreateRotation(RotationDegrees * Math.PI / 180)
        * Matrix.CreateTranslation(rect.Center.X, rect.Center.Y);
}

public interface IEmbeddedRasterizer
{
    PageImage? Rasterize(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform, out LayoutRect area, string? language = null);

    PageImage? Rasterize(Avalonia.Media.Drawing drawing, LayoutRect area);
}

public sealed class EmbeddedRasterizer(IContentPainter painter, IBitmapPixels pixels, PulseOffice.Drawing.Printing.IOriginalImageSources originals) : IEmbeddedRasterizer
{
    private const double PixelsPerPoint = 4;
    private const int MaximumSide = 4000;

    public PageImage? Rasterize(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform, out LayoutRect area, string? language = null)
    {
        area = RotatedRect.Around(bounds, transform.RotationDegrees);
        if (!painter.CanPaint(content) || area.Width <= 0 || area.Height <= 0) return null;
        var scale = Math.Min(PixelsPerPoint, MaximumSide / Math.Max(area.Width, area.Height));
        var width = Math.Max(1, (int)Math.Ceiling(area.Width * scale));
        var height = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        var local = new Rect(bounds.X - area.X, bounds.Y - area.Y, bounds.Width, bounds.Height);
        var image = Picture(width, height, context =>
        {
            using var zoom = context.PushTransform(Matrix.CreateScale(scale, scale));
            using var turn = context.PushTransform(transform.Around(local));
            painter.Paint(context, content, local, 1, new PulseOffice.UI.Controls.Shapes.ShapeSurroundings() { Language = language });
        });
        return image with { Source = image.Alpha is null ? originals.Original(content, transform.RotationDegrees, transform.Flipped) : null };
    }

    public PageImage? Rasterize(Avalonia.Media.Drawing drawing, LayoutRect area)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        if (area.Width <= 0 || area.Height <= 0) return null;
        var scale = Math.Min(PixelsPerPoint, MaximumSide / Math.Max(area.Width, area.Height));
        var width = Math.Max(1, (int)Math.Ceiling(area.Width * scale));
        var height = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        return Picture(width, height, context =>
        {
            using var zoom = context.PushTransform(Matrix.CreateTranslation(-area.X, -area.Y) * Matrix.CreateScale(scale, scale));
            drawing.Draw(context);
        });
    }

    private PageImage Picture(int width, int height, Action<DrawingContext> paint)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
            paint(context);
        var image = pixels.Read(bitmap);
        var count = image.Width * image.Height;
        var rgb = new byte[count * 3];
        var alpha = new byte[count];
        var opaque = true;
        for (var index = 0; index < count && index * 4 + 3 < image.Pixels.Length; index++)
        {
            var source = index * 4;
            var opacity = image.Pixels[source + 3];
            rgb[index * 3] = Straight(image.Pixels[source + 2], opacity);
            rgb[index * 3 + 1] = Straight(image.Pixels[source + 1], opacity);
            rgb[index * 3 + 2] = Straight(image.Pixels[source], opacity);
            alpha[index] = opacity;
            opaque &= alpha[index] == 255;
        }
        return new PageImage(image.Width, image.Height, rgb) { Alpha = opaque ? null : alpha };
    }

    private byte Straight(byte premultiplied, byte opacity) =>
        opacity switch
        {
            0 => 255,
            255 => premultiplied,
            _ => (byte)Math.Min(255, (premultiplied * 255 + opacity / 2) / opacity),
        };
}
