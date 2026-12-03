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
}

public sealed class PrintPageRasterizer(IPageCanvasFactory canvases) : IPrintPageRasterizer
{
    public IPrintPageSource Pages(IPrintableDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new RasterPages(document, canvases);
    }

    private sealed class RasterPages(IPrintableDocument document, IPageCanvasFactory canvases) : IPrintPageSource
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
            using var bitmap = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight), new Vector(96, 96));
            using (var context = bitmap.CreateDrawingContext())
            {
                context.FillRectangle(Brushes.White, new Rect(0, 0, pixelWidth, pixelHeight));
                using (context.PushClip(new Rect(0, 0, pixelWidth, pixelHeight)))
                    document.PaintPage(index, canvases.Create(context, size, scale));
            }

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
