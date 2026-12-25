using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class MirroredDrawingTests(HeadlessDesktopSession headless)
{
    private static Window Shown(Control content, FlowDirection direction)
    {
        var window = new Window { Width = 400, Height = 120, FlowDirection = direction, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static byte[] Pixels(Control content, FlowDirection direction)
    {
        var window = Shown(content, direction);
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            var stride = frame.PixelSize.Width * 4;
            var pixels = new byte[stride * frame.PixelSize.Height];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(new PixelRect(frame.PixelSize), handle.AddrOfPinnedObject(), pixels.Length, stride);
            }
            finally
            {
                handle.Free();
            }
            return pixels;
        }
        finally
        {
            window.Close();
        }
    }

    private static IconView Icon(IconGeometry icon) => new(icon, 80) { Foreground = Brushes.Black };

    [Fact]
    public Task Only_the_listed_icons_turn_round() => headless.Session.Dispatch(() =>
    {
        var clock = new IconGeometry("M4 4h10v4H4z");
        Assert.Equal(Pixels(Icon(clock), FlowDirection.LeftToRight), Pixels(Icon(clock), FlowDirection.RightToLeft));

        Assert.True(InterfaceGlyphs.ArrowLeft.Mirrors);
        Assert.False(InterfaceGlyphs.Play.Mirrors);
        Assert.NotEqual(Pixels(Icon(InterfaceGlyphs.ArrowLeft), FlowDirection.LeftToRight), Pixels(Icon(InterfaceGlyphs.ArrowLeft), FlowDirection.RightToLeft));
        Assert.Equal(Pixels(Icon(InterfaceGlyphs.ArrowRight), FlowDirection.LeftToRight), Pixels(Icon(InterfaceGlyphs.ArrowLeft), FlowDirection.RightToLeft));
    }, CancellationToken.None);

    private sealed class Label(string text) : Control
    {
        public override void Render(DrawingContext context) =>
            context.DrawLabel(this, new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection, Typeface.Default, 40, Brushes.Black), new Point(100, 10));
    }

    [Fact]
    public Task A_label_drawn_in_a_mirrored_control_changes_place_but_is_not_reversed() => headless.Session.Dispatch(() =>
    {
        const string word = "FLR";
        var width = new FormattedText(word, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 40, Brushes.Black).Width;
        var left = Pixels(new Label(word) { Margin = new Thickness(0) }, FlowDirection.LeftToRight);
        var shift = 400 - 100 - width - 100;
        var right = Pixels(new Label(word) { Margin = new Thickness(Math.Round(shift), 0, -Math.Round(shift), 0) }, FlowDirection.RightToLeft);

        Assert.InRange(Differences(left, right), 0, left.Length / 4 / 100);
        Assert.True(Differences(left, new byte[left.Length]) > 0);
    }, CancellationToken.None);

    private static int Differences(byte[] one, byte[] other)
    {
        var count = 0;
        for (var index = 0; index < one.Length; index += 4)
            if (Math.Abs(one[index] - other[index]) > 90) count++;
        return count;
    }
}
