using Avalonia;
using Avalonia.Media.Imaging;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Shapes.Painting;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class VectorPictureDrawingTests(HeadlessDesktopSession headless)
{
    private const string Head = "<svg xmlns=\"http://www.w3.org/2000/svg\" ";

    private sealed class RedLeftHalf : IVectorRasterizer
    {
        public int Calls { get; private set; }

        public byte[]? Png(byte[] svg, int pixelWidth, int pixelHeight)
        {
            Calls++;
            using var bitmap = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight));
            using (var context = bitmap.CreateDrawingContext()) context.FillRectangle(Avalonia.Media.Brushes.Red, new Rect(0, 0, pixelWidth / 2.0, pixelHeight));
            using var stream = new MemoryStream();
            bitmap.Save(stream, new PngBitmapEncoderOptions());
            return stream.ToArray();
        }
    }

    [Fact]
    public Task A_picture_with_text_is_drawn_over_its_whole_frame_mirrored_in_place_and_rasterized_once() => headless.Session.Dispatch(() =>
    {
        var rasterizer = new RedLeftHalf();
        var painter = new VectorPainter(new VectorOutlineReader(), rasterizer);
        var vector = new VectorGraphicObject
        {
            Id = "v",
            FlipHorizontal = true,
            Asset = new VectorAsset { Id = "v", Name = "v", SourceKind = VectorSourceKind.InlineSvg, SvgContent = Head + "viewBox=\"0 0 40 20\"><text>a</text></svg>" },
        };
        using var bitmap = new RenderTargetBitmap(new PixelSize(60, 30));
        for (var frame = 0; frame < 3; frame++)
            using (var context = bitmap.CreateDrawingContext())
                painter.Paint(context, vector, new Rect(20, 10, 40, 20));

        var pixels = new BitmapPixels().Read(bitmap);
        int Alpha(int x, int y) => pixels.Pixels[(y * pixels.Width + x) * 4 + 3];

        Assert.Equal(1, rasterizer.Calls);
        Assert.Equal([0, 255, 0], new[] { Alpha(25, 20), Alpha(50, 20), Alpha(50, 5) });
    }, CancellationToken.None);
}
