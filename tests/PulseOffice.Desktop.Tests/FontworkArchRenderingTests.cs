using Avalonia;
using Avalonia.Media.Imaging;
using PulseOffice.Drawing.Fontwork;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class FontworkArchRenderingTests(HeadlessDesktopSession headless)
{
    private const int Width = 360;
    private const int Height = 90;

    [Fact]
    public Task An_arch_in_a_wide_frame_still_bends_its_text() => headless.Session.Dispatch(() =>
    {
        var pixels = Render(new FontworkObject { Id = "f", Text = "Titolo", Warp = FontworkWarp.ArchUp });
        var columns = Enumerable.Range(0, Width).Where(x => Bottom(pixels, x) is not null).ToList();

        Assert.NotEmpty(columns);
        var quarter = (columns[^1] - columns[0]) / 4;
        var end = Centre(pixels, columns[0], columns[0] + quarter);
        var middle = Centre(pixels, columns[0] + (int)(1.5 * quarter), columns[0] + (int)(2.5 * quarter));
        Assert.True(end - middle > 4, $"ends at {end}, middle at {middle}");
    }, CancellationToken.None);

    private double Centre(byte[] pixels, int from, int to)
    {
        var rows = new List<int>();
        for (var x = from; x <= to; x++)
            for (var y = 0; y < Height; y++)
                if (pixels[(y * Width + x) * 4 + 3] > 128) rows.Add(y);
        return rows.Count == 0 ? 0 : rows.Average();
    }

    private int? Bottom(byte[] pixels, int x)
    {
        for (var y = Height - 1; y >= 0; y--)
            if (pixels[(y * Width + x) * 4 + 3] > 128) return y;
        return null;
    }

    private byte[] Render(FontworkObject fontwork)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext(true))
            new FontworkRenderer().Render(context, fontwork, new Rect(0, 0, Width, Height));

        var pixels = new byte[Width * Height * 4];
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(pixels.Length);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, Width, Height), buffer, pixels.Length, Width * 4);
            System.Runtime.InteropServices.Marshal.Copy(buffer, pixels, 0, pixels.Length);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }
        return pixels;
    }
}
