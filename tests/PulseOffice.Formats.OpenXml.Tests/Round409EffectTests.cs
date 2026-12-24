using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;
using Xunit;
using F = PulseOffice.Formats.OpenXml.Tests.Round409ShapeLookFixture;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round409EffectTests(F fixture) : IClassFixture<F>
{
    private static string Ellipse(uint id, string name, string effects, string body = "<a:bodyPr/>") =>
        F.Box(id, name, "<a:prstGeom prst=\"ellipse\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"336699\"/></a:solidFill>" + effects, body);

    private static ShapeObject Shape(Presentation deck) =>
        deck.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<ShapeObject>().Single();

    [Fact]
    public void Inner_shadow_reflection_and_perspective_shadow_cross_both_formats()
    {
        var deck = fixture.Foreign(Ellipse(60, "Reflect",
            "<a:effectLst><a:innerShdw blurRad=\"63500\" dist=\"50800\" dir=\"13500000\"><a:srgbClr val=\"112233\"><a:alpha val=\"60000\"/></a:srgbClr></a:innerShdw>"
            + "<a:outerShdw blurRad=\"38100\" dist=\"25400\" dir=\"5400000\" sx=\"90000\" sy=\"-23000\" kx=\"-800400\" algn=\"bl\"><a:srgbClr val=\"000000\"/></a:outerShdw>"
            + "<a:reflection blurRad=\"6350\" stA=\"52000\" endA=\"300\" endPos=\"35000\" dist=\"12700\" dir=\"5400000\" sy=\"-100000\" algn=\"bl\"/></a:effectLst>"));
        foreach (var crossed in new[] { deck, fixture.ThroughPptx(deck), fixture.ThroughOdp(deck) })
        {
            var style = Shape(crossed).Style;
            Assert.True(style.InnerShadow.Enabled);
            Assert.Equal("#112233", style.InnerShadow.ColorHex, ignoreCase: true);
            Assert.True(style.Reflection.Enabled);
            Assert.Equal(0.35, style.Reflection.EndPosition, 2);
            Assert.Equal(-0.23, style.Shadow.ScaleY, 2);
            Assert.Equal("bl", style.Shadow.Alignment);
        }
    }

    [Fact]
    public void A_preset_shadow_keeps_its_preset()
    {
        var deck = fixture.Foreign(Ellipse(61, "Preset", "<a:effectLst><a:prstShdw prst=\"shdw13\" dist=\"38100\" dir=\"2700000\"><a:srgbClr val=\"808080\"/></a:prstShdw></a:effectLst>"));
        Assert.Equal("shdw13", Shape(deck).Style.Shadow.Preset);
        fixture.ThroughPptx(deck, out var xml);
        Assert.Contains("prst=\"shdw13\"", xml, StringComparison.Ordinal);
        Assert.Equal("shdw13", Shape(fixture.ThroughOdp(deck)).Style.Shadow.Preset);
    }

    [Fact]
    public void Shapes_without_text_attributes_use_the_drawingml_defaults()
    {
        var text = Shape(fixture.Foreign(Ellipse(62, "Radial", string.Empty))).Style.Text;
        Assert.Equal(TextVerticalPlacement.Top, text.Vertical);
        Assert.Equal(TextHorizontalPlacement.Left, text.Horizontal);
        Assert.Equal(new PulseOffice.Foundation.Units.Emu(91440).ToTwips(), text.Inset);
        Assert.False(text.AutomaticColor);
        Assert.Equal("#000000", text.ColorHex);
        Assert.Equal(fixture.Themes.Default.Fonts.Minor, text.Family);
    }

    [Fact]
    public void An_automatic_text_colour_survives_our_own_pptx()
    {
        var deck = fixture.Empty();
        deck.Slides[0].Add(new ObjectElement
        {
            Id = "auto",
            Bounds = new PulseOffice.Foundation.Units.DocumentRect(PulseOffice.Foundation.Units.Twip.Zero, PulseOffice.Foundation.Units.Twip.Zero, PulseOffice.Foundation.Units.Twip.FromCentimeters(3), PulseOffice.Foundation.Units.Twip.FromCentimeters(2)),
            Content = new ShapeObject { Id = "auto", Shape = ShapeKind.Ellipse, Text = "Auto", Style = ShapeStyle.Default with { Text = ShapeTextStyle.Default with { AutomaticColor = true } } },
        });
        Assert.True(Shape(fixture.ThroughPptx(deck)).Style.Text.AutomaticColor);
    }

    [Fact]
    public void Pictures_keep_their_crop_to_shape_outline_and_shadow()
    {
        var picture = $"<p:pic {F.Namespaces}><p:nvPicPr><p:cNvPr id=\"63\" name=\"Photo\"/><p:cNvPicPr/><p:nvPr/></p:nvPicPr>"
            + "<p:blipFill><a:blip r:embed=\"{rel}\"/><a:srcRect l=\"30000\" r=\"10000\"/><a:stretch><a:fillRect/></a:stretch></p:blipFill>"
            + "<p:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"914400\" cy=\"914400\"/></a:xfrm><a:prstGeom prst=\"ellipse\"><a:avLst/></a:prstGeom>"
            + "<a:ln w=\"38100\"><a:solidFill><a:srgbClr val=\"ED7D31\"/></a:solidFill></a:ln>"
            + "<a:effectLst><a:outerShdw blurRad=\"50800\" dist=\"38100\" dir=\"2700000\"><a:srgbClr val=\"000000\"/></a:outerShdw></a:effectLst></p:spPr></p:pic>";
        var deck = fixture.Foreign([picture], picture: true);
        foreach (var crossed in new[] { deck, fixture.ThroughPptx(deck), fixture.ThroughOdp(deck) })
        {
            var image = crossed.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<RasterImageObject>().Single();
            Assert.Equal(ShapeKind.Ellipse, image.Clip);
            Assert.Equal("#ED7D31", image.Frame.Line.ColorHex, ignoreCase: true);
            Assert.True(image.Frame.Shadow.Enabled);
            Assert.Equal(0.3, image.Crop.Left, 2);
        }
    }

    [Fact]
    public void Group_effects_cross_both_formats()
    {
        var group = $"<p:grpSp {F.Namespaces}><p:nvGrpSpPr><p:cNvPr id=\"64\" name=\"Group\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
            + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"1828800\" cy=\"914400\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"1828800\" cy=\"914400\"/></a:xfrm>"
            + "<a:effectLst><a:outerShdw blurRad=\"50800\" dist=\"38100\" dir=\"2700000\"><a:srgbClr val=\"000000\"/></a:outerShdw></a:effectLst></p:grpSpPr>"
            + Ellipse(65, "G1", string.Empty).Replace($" {F.Namespaces}", string.Empty, StringComparison.Ordinal)
            + Ellipse(66, "G2", string.Empty).Replace($" {F.Namespaces}", string.Empty, StringComparison.Ordinal).Replace("914400\" y=\"914400", "0\" y=\"0", StringComparison.Ordinal)
            + "</p:grpSp>";
        var deck = fixture.Foreign(group);
        foreach (var crossed in new[] { deck, fixture.ThroughPptx(deck), fixture.ThroughOdp(deck) })
            Assert.True(crossed.Slides[0].Groups.Single().Effects!.Shadow.Enabled);
    }
}
