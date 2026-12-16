using Avalonia;
using Avalonia.Media.Imaging;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class RunEffectsPaintingTests(HeadlessDesktopSession headless)
{
    private const int Width = 200;
    private const int Height = 60;

    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    [Fact]
    public Task Shadowed_text_inks_more_and_outlined_text_less_than_plain_text() => headless.Session.Dispatch(() =>
    {
        var plain = Ink(new TextRun("HHHH") { Bold = true });
        var shadowed = Ink(new TextRun("HHHH") { Bold = true, Shadow = true });
        var outlined = Ink(new TextRun("HHHH") { Bold = true, Outline = true });

        Assert.True(plain > 0);
        Assert.True(shadowed > plain * 1.1, $"{shadowed} vs {plain}");
        Assert.InRange(outlined, 1, plain * 0.9);
    }, CancellationToken.None);

    [Fact]
    public Task Outlined_text_keeps_its_underline_and_strike_lines() => headless.Session.Dispatch(() =>
    {
        var outlined = Ink(new TextRun("HHHH") { Bold = true, Outline = true });
        var decorated = Ink(new TextRun("HHHH") { Bold = true, Outline = true, Underline = true, Strikethrough = true });

        Assert.True(decorated > outlined * 1.1, $"{decorated} vs {outlined}");
    }, CancellationToken.None);

    private int Ink(TextRun run)
    {
        var text = new RichText(PlaceholderRole.Body, [new TextParagraph(run.Text) { FontSize = 20, Runs = [run] }]);
        using var bitmap = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext(true))
            new RichTextFramePainter(new TextFrameComposer(new ListLabels())).Paint(new RichTextScene(context, new Rect(0, 0, Width, Height), 0.1, new PlainTheme(), new TextFields()), text);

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
        return Enumerable.Range(0, Width * Height).Count(index => pixels[index * 4 + 3] > 40);
    }
}
