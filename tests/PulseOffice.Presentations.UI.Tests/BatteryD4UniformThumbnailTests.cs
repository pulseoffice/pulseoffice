using Avalonia;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class BatteryD4UniformThumbnailTests
{
    [Fact]
    public void A_thumbnail_is_the_full_size_slide_scaled_uniformly_into_its_frame()
    {
        var size = SlideSize.Widescreen;
        var target = new Rect(5, 3, 160, 90);

        var frame = new UniformSlideRendering().Plan(size, target);

        Assert.Equal(size.Width.Value / SlideView.TwipsPerPixel, frame.Full.Width, 6);
        var corner = frame.Full.BottomRight.Transform(frame.Transform);
        Assert.Equal(target.Right, corner.X, 3);
        Assert.Equal(target.Y + frame.Full.Height * (target.Width / frame.Full.Width), corner.Y, 3);
        Assert.Equal(frame.Transform.M11, frame.Transform.M22, 9);
    }
}
