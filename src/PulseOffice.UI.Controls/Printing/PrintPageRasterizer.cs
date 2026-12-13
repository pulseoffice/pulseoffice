using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using PulseOffice.Foundation.Units;
using PulseOffice.Platform;
using PulseOffice.Printing;

namespace PulseOffice.UI.Controls.Printing;

public interface IPrintPageRasterizer
{
    IPrintPageSource Pages(IPrintableDocument document);

    byte[] Png(IPrintableDocument document, int index, double pixelsPerPoint);
}

public sealed class PrintPageRasterizer(IPageCanvasFactory canvases) : IPrintPageRasterizer
{
    public IPrintPageSource Pages(IPrintableDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new RasterPages(document, this);
    }

    public byte[] Png(IPrintableDocument document, int index, double pixelsPerPoint)
    {
        ArgumentNullException.ThrowIfNull(document);
        var size = document.PageSize(index);
        using var bitmap = Draw(document, index, Pixels(size.Width), Pixels(size.Height), pixelsPerPoint);
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();

        int Pixels(Twip length) => Math.Max(1, (int)Math.Ceiling(length.ToPoints() * pixelsPerPoint));
    }

    private RenderTargetBitmap Draw(IPrintableDocument document, int index, int pixelWidth, int pixelHeight, double scale)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight), new Vector(96, 96));
        using var context = bitmap.CreateDrawingContext();
        var page = new Rect(0, 0, pixelWidth, pixelHeight);
        context.FillRectangle(Brushes.White, page);
        using (context.PushClip(page))
            document.PaintPage(index, canvases.Create(context, document.PageSize(index), scale));
        return bitmap;
    }

    private sealed class RasterPages(IPrintableDocument document, PrintPageRasterizer rasterizer) : IPrintPageSource
    {
        public int PageCount => document.PageCount;

        public PrintPageSize PageSize(int index)
        {
            var size = document.PageSize(index);
            return new PrintPageSize(size.Width.ToPoints(), size.Height.ToPoints());
        }

        public async Task<PrintBitmap> RenderAsync(int index, int pixelWidth, int pixelHeight, CancellationToken ct = default) =>
            await Dispatcher.UIThread.InvokeAsync(() => Render(index, pixelWidth, pixelHeight), DispatcherPriority.Background, ct);

        private PrintBitmap Render(int index, int pixelWidth, int pixelHeight)
        {
            var size = document.PageSize(index);
            var scale = pixelWidth / Math.Max(1, size.Width.ToPoints());
            using var bitmap = rasterizer.Draw(document, index, pixelWidth, pixelHeight, scale);

            var stride = pixelWidth * 4;
            var pixels = new byte[stride * pixelHeight];
            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                bitmap.CopyPixels(new PixelRect(0, 0, pixelWidth, pixelHeight), pinned.AddrOfPinnedObject(), pixels.Length, stride);
            }
            finally
            {
                pinned.Free();
            }

            if (bitmap.Format is { } format && format == Avalonia.Platform.PixelFormat.Rgba8888)
                for (var offset = 0; offset < pixels.Length; offset += 4) (pixels[offset], pixels[offset + 2]) = (pixels[offset + 2], pixels[offset]);
            return new PrintBitmap(pixelWidth, pixelHeight, pixels);
        }
    }
}
