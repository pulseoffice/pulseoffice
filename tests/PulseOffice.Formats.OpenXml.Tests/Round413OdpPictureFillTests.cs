using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;
using Xunit;
using F = PulseOffice.Formats.OpenXml.Tests.Round409ShapeLookFixture;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round413OdpPictureFillTests(F fixture) : IClassFixture<F>
{
    private static ShapeFill Fill(Presentation deck) => deck.Slides[0].Elements.OfType<TextElement>().Single(element => element.Text.PlainText == "Text").Backdrop!.Fill;

    [Fact]
    public void A_scaled_tile_is_written_with_its_native_size_and_offset_and_read_back_as_a_scale()
    {
        var deck = fixture.Foreign([F.Box(61, "Tile", "<a:blipFill><a:blip r:embed=\"{rel}\"/><a:tile tx=\"12700\" ty=\"0\" sx=\"50000\" sy=\"50000\" flip=\"none\" algn=\"tl\"/></a:blipFill>")], picture: true);
        var natural = new PulseOffice.Drawing.Assets.ImageHeader().NaturalTwips(F.Png)!.Value;

        var crossed = fixture.ThroughOdp(deck, out var xml);

        var expectedWidth = Math.Round(new PulseOffice.Foundation.Units.Twip((int)Math.Round(natural.Width * 0.5)).ToCentimeters(), 3).ToString(System.Globalization.CultureInfo.InvariantCulture) + "cm";
        Assert.Contains($"draw:fill-image-width=\"{expectedWidth}\"", xml, StringComparison.Ordinal);
        Assert.Contains("draw:fill-image-ref-point-x=", xml, StringComparison.Ordinal);
        var bitmap = Fill(crossed).Bitmap!;
        Assert.Equal(0.5, bitmap.TileScaleX, 3);
        Assert.False(bitmap.HasChosenTileSize);
        Assert.Equal(20, bitmap.TileOffsetX.Value);
    }

    [Fact]
    public void A_picture_cropped_to_an_ellipse_is_written_as_a_shape_filled_with_it_and_read_back_as_the_picture()
    {
        var crossed = fixture.ThroughOdp(Clipped(default), out var xml);

        Assert.Contains("draw:type=\"ooxml-ellipse\"", xml, StringComparison.Ordinal);
        Assert.Contains("draw:fill=\"bitmap\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<draw:image ", xml, StringComparison.Ordinal);
        AssertClipped(crossed);
    }

    [Fact]
    public void A_picture_cropped_to_an_ellipse_survives_the_flat_format()
    {
        using var stream = new MemoryStream();
        Assert.True(new PulseOffice.Formats.Odf.FlatOdpWriter().Write(Clipped(default), stream).Succeeded);
        stream.Position = 0;

        AssertClipped(new PulseOffice.Formats.Odf.OdpReader(fixture.Themes, fixture.Masters).Read(stream).Value!);
    }

    [Fact]
    public void A_picture_both_trimmed_and_cropped_to_an_ellipse_fills_the_shape_with_its_visible_part()
    {
        using var halves = new SkiaSharp.SKBitmap(2, 2);
        halves.Erase(SkiaSharp.SKColors.Red);
        halves.SetPixel(1, 0, SkiaSharp.SKColors.Blue);
        halves.SetPixel(1, 1, SkiaSharp.SKColors.Blue);
        var png = halves.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
        using var stream = new MemoryStream();
        var writer = new PulseOffice.Formats.Odf.OdpWriter(false, new PulseOffice.Formats.Rasterizing.SkiaVectorRasterizer());
        Assert.True(writer.Write(Clipped((0.5, 0, 0, 0), png), stream).Succeeded);
        stream.Position = 0;

        var crossed = new PulseOffice.Formats.Odf.OdpReader(fixture.Themes, fixture.Masters).Read(stream).Value!;

        Assert.Equal(ShapeKind.Ellipse, Picture(crossed).Clip);
        Assert.Equal(png, Picture(crossed).Data.ToArray());
        Assert.Equal(0.5, Picture(crossed).Crop.Left, 2);
        stream.Position = 0;
        using var archive = new System.IO.Compression.ZipArchive(stream);
        using var entry = archive.Entries.Single(entry => entry.Name.EndsWith("-cropped.png", StringComparison.Ordinal)).Open();
        using var copy = new MemoryStream();
        entry.CopyTo(copy);
        using var visible = SkiaSharp.SKBitmap.Decode(copy.ToArray());
        var pixel = visible.GetPixel(visible.Width - 4, visible.Height / 2);
        Assert.True(pixel.Blue > 200 && pixel.Red < 60, pixel.ToString());
    }

    private static PulseOffice.Drawing.Assets.RasterImageObject Picture(Presentation deck) =>
        Assert.IsType<PulseOffice.Drawing.Assets.RasterImageObject>(Assert.Single(deck.Slides[0].Elements.OfType<ObjectElement>()).Content);

    private static void AssertClipped(Presentation deck)
    {
        Assert.Equal(ShapeKind.Ellipse, Picture(deck).Clip);
        Assert.Equal(F.Png, Picture(deck).Data.ToArray());
    }

    private Presentation Clipped((double Left, double Top, double Right, double Bottom) crop, byte[]? data = null)
    {
        var deck = fixture.Empty();
        var picture = new PulseOffice.Drawing.Assets.RasterImageObject { Id = "p", Data = data ?? F.Png, MediaType = "image/png", Clip = ShapeKind.Ellipse, Crop = crop };
        deck.Slides[0].Add(new ObjectElement
        {
            Id = "p",
            Bounds = new PulseOffice.Foundation.Units.DocumentRect(PulseOffice.Foundation.Units.Twip.FromCentimeters(2), PulseOffice.Foundation.Units.Twip.FromCentimeters(2), PulseOffice.Foundation.Units.Twip.FromCentimeters(4), PulseOffice.Foundation.Units.Twip.FromCentimeters(3)),
            Content = picture,
        });
        return deck;
    }
}
