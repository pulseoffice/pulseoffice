using Avalonia;
using Avalonia.Media;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round417PaintingTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task A_pattern_too_small_to_see_is_the_mix_of_its_colours() => Session.Dispatch(() =>
    {
        var fill = ShapeFill.Default with
        {
            Kind = ShapeFillKind.Hatch,
            Hatch = new DrawingPatternPresets().Read("pct50", new ShapeHatch { ColorHex = "#000000", BackgroundHex = "#FFFFFF" }),
        };
        var brushes = new ShapeBrushes(new BitmapPixels(), new DrawingPatternBits(), new DrawingPatternPresets());

        var small = Assert.IsType<SolidColorBrush>(brushes.Fill(fill, new Rect(0, 0, 100, 100), 0.1));

        Assert.InRange(small.Color.R, (byte)120, (byte)136);
        Assert.IsType<ImageBrush>(brushes.Fill(fill, new Rect(0, 0, 100, 100), 1));
    }, CancellationToken.None);

    [Fact]
    public Task Tiles_are_laid_into_one_picture_that_covers_the_shape() => Session.Dispatch(() =>
    {
        var pixels = new BitmapPixels();
        var picture = pixels.EncodePng(pixels.Create(new PulseOffice.Drawing.Assets.Filters.BgraImage(new byte[16], 2, 2)));
        var bitmap = new ShapeBitmap { Data = picture, Tiled = true, TileFlip = "x", TileOffsetX = PulseOffice.Foundation.Units.Twip.FromPoints(10), TileWidth = PulseOffice.Foundation.Units.Twip.FromPoints(30), TileHeight = PulseOffice.Foundation.Units.Twip.FromPoints(25) };

        var brush = Assert.IsType<ImageBrush>(new ShapeBrushes().Fill(ShapeFill.Default with { Kind = ShapeFillKind.Bitmap, Bitmap = bitmap }, new Rect(0, 0, 100, 50)));

        Assert.Equal(new Rect(0, 0, 180, 50), brush.DestinationRect.Rect);
        Assert.Equal(-50, brush.Transform!.Value.M31);
    }, CancellationToken.None);

    [Theory]
    [InlineData("Georgia")]
    [InlineData("Verdana")]
    [InlineData("Trebuchet MS")]
    public void Common_office_families_have_substitutes(string family) => Assert.NotEmpty(new MetricCompatibleSubstitutes().For(family));
}
