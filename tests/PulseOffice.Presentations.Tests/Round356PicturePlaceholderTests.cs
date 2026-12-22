using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round356PicturePlaceholderTests
{
    private readonly PicturePlaceholders _pictures = new();

    [Fact]
    public void A_picture_fills_its_placeholder_frame_cropped_to_cover_it()
    {
        var master = new MasterFactory().CreateStandard(new ThemeCatalog().Default);
        var slide = new SlideFactory().Create("s", master, SlideLayout.PictureWithCaption);
        var placeholder = _pictures.Target(slide, null)!;
        var picture = new ObjectElement
        {
            Id = "p",
            Bounds = new DocumentRect(new Twip(0), new Twip(0), new Twip(1200), new Twip(800)),
            Content = new RasterImageObject { Id = "p", Data = new byte[] { 1 }, MediaType = "image/png", PixelWidth = 1200, PixelHeight = 800 },
        };

        var filled = _pictures.Fill(placeholder, picture);

        Assert.Equal(placeholder.Bounds, filled.Bounds);
        var crop = ((RasterImageObject)filled.Content).Crop;
        var frame = (double)placeholder.Bounds.Width.Value / placeholder.Bounds.Height.Value;
        var shown = 1200.0 * (1 - crop.Left - crop.Right) / (800.0 * (1 - crop.Top - crop.Bottom));
        Assert.Equal(frame, shown, 3);
    }
}
