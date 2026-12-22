using Avalonia;
using Avalonia.Media.Imaging;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round348SoftEdgeTests(HeadlessDesktopSession headless)
{
    private const int Size = 60;

    [Fact]
    public Task Soft_edges_fade_inwards_and_paint_nothing_outside_the_shape() => headless.Session.Dispatch(() =>
    {
        var pixels = Render(new ShapeObject
        {
            Id = "s",
            Shape = ShapeKind.Rectangle,
            Style = ShapeStyle.Default with { SoftEdge = Twip.FromPoints(6) },
        });

        Assert.Equal(0, Alpha(pixels, 17, 30));
        Assert.True(Alpha(pixels, 30, 30) > Alpha(pixels, 21, 30));
    }, CancellationToken.None);

    private static byte Alpha(byte[] pixels, int x, int y) => pixels[(y * Size + x) * 4 + 3];

    private static byte[] Render(ShapeObject shape)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(Size, Size), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext(true))
            new ShapeRenderer().Render(context, shape, new Rect(20, 20, 20, 20));

        var pixels = new byte[Size * Size * 4];
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(pixels.Length);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, Size, Size), buffer, pixels.Length, Size * 4);
            System.Runtime.InteropServices.Marshal.Copy(buffer, pixels, 0, pixels.Length);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }
        return pixels;
    }
}
