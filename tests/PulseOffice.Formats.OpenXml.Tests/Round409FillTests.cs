using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;
using Xunit;
using F = PulseOffice.Formats.OpenXml.Tests.Round409ShapeLookFixture;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round409FillTests(F fixture) : IClassFixture<F>
{
    private static ShapeFill Fill(Presentation deck) => deck.Slides[0].Elements.OfType<TextElement>().Single(element => element.Text.PlainText == "Text").Backdrop!.Fill;

    [Fact]
    public void A_picture_fill_of_a_text_rectangle_is_read_with_its_relationship_and_crop()
    {
        var deck = fixture.Foreign([F.Box(50, "PicCrop", "<a:blipFill><a:blip r:embed=\"{rel}\"/><a:srcRect l=\"10000\" t=\"20000\" r=\"30000\" b=\"5000\"/><a:stretch><a:fillRect/></a:stretch></a:blipFill>")], picture: true);
        var fill = Fill(deck);
        Assert.Equal(ShapeFillKind.Bitmap, fill.Kind);
        Assert.Equal(0.1, fill.Bitmap!.CropLeft, 3);
        Assert.Equal(0.3, fill.Bitmap.CropRight, 3);

        var pptx = Fill(fixture.ThroughPptx(deck, out var xml));
        Assert.DoesNotContain("2563EB", xml, StringComparison.Ordinal);
        Assert.Equal(0.2, pptx.Bitmap!.CropTop, 3);
        Assert.Equal(0.05, Fill(fixture.ThroughOdp(deck)).Bitmap!.CropBottom, 3);
    }

    [Fact]
    public void Tile_scale_offset_alignment_and_flip_cross_both_formats()
    {
        var deck = fixture.Foreign([F.Box(51, "Tile", "<a:blipFill><a:blip r:embed=\"{rel}\"/><a:tile tx=\"12700\" ty=\"25400\" sx=\"50000\" sy=\"75000\" flip=\"xy\" algn=\"ctr\"/></a:blipFill>")], picture: true);
        foreach (var crossed in new[] { deck, fixture.ThroughPptx(deck), fixture.ThroughOdp(deck) })
        {
            var bitmap = Fill(crossed).Bitmap!;
            Assert.True(bitmap.Tiled);
            Assert.Equal(0.5, bitmap.TileScaleX, 3);
            Assert.Equal(0.75, bitmap.TileScaleY, 3);
            Assert.Equal("xy", bitmap.TileFlip);
            Assert.Equal("ctr", bitmap.TileAlignment);
            Assert.Equal(20, bitmap.TileOffsetX.Value);
        }
    }

    [Fact]
    public void Pattern_presets_keep_their_identity_and_direction()
    {
        var deck = fixture.Foreign(F.Box(52, "Pattern", "<a:pattFill prst=\"dkDnDiag\"><a:fgClr><a:srgbClr val=\"000000\"/></a:fgClr><a:bgClr><a:srgbClr val=\"FFFFFF\"/></a:bgClr></a:pattFill>"));
        var hatch = Fill(deck).Hatch;
        Assert.Equal(135, hatch.AngleDegrees, 3);
        Assert.Equal("dkDnDiag", hatch.Preset);
        fixture.ThroughPptx(deck, out var xml);
        Assert.Contains("prst=\"dkDnDiag\"", xml, StringComparison.Ordinal);
        Assert.Equal("dkDnDiag", Fill(fixture.ThroughOdp(deck)).Hatch.Preset);
    }

    [Fact]
    public void Every_drawingml_pattern_preset_is_known_and_none_is_declared_lost()
    {
        var presets = new DrawingPatternPresets();
        Assert.Equal(54, presets.All.Select(preset => preset.Token).Distinct().Count());
        foreach (var preset in presets.All)
        {
            var hatch = presets.Read(preset.Token, ShapeHatch.Default);
            Assert.Equal(preset.Token, presets.Token(hatch));
            Assert.False(presets.Loses(hatch));
        }
        Assert.Equal("horz", presets.Token(ShapeHatch.Default with { AngleDegrees = 0, Distance = PulseOffice.Foundation.Units.Twip.FromPoints(4) }));
        Assert.True(presets.Loses(ShapeHatch.Default with { AngleDegrees = 30 }));
    }

    [Fact]
    public void Gradient_stops_keep_their_own_transparency_and_scaling()
    {
        var deck = fixture.Foreign(F.Box(53, "Gradient3",
            "<a:gradFill><a:gsLst><a:gs pos=\"0\"><a:srgbClr val=\"FF0000\"/></a:gs><a:gs pos=\"50000\"><a:srgbClr val=\"00FF00\"><a:alpha val=\"50000\"/></a:srgbClr></a:gs><a:gs pos=\"100000\"><a:srgbClr val=\"0000FF\"/></a:gs></a:gsLst><a:lin ang=\"0\" scaled=\"0\"/></a:gradFill>"));
        foreach (var crossed in new[] { deck, fixture.ThroughPptx(deck), fixture.ThroughOdp(deck) })
        {
            var fill = Fill(crossed);
            Assert.Equal(1, fill.Opacity, 3);
            Assert.Equal([1, 0.5, 1], fill.Gradient.Stops.Select(stop => Math.Round(stop.Opacity, 2)));
        }
        fixture.ThroughPptx(deck, out var xml);
        Assert.Contains("scaled=\"0\"", xml, StringComparison.Ordinal);
    }
}
