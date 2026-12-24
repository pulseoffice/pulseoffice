using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;
using Xunit;
using F = PulseOffice.Formats.OpenXml.Tests.Round409ShapeLookFixture;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round409TextBoxLookTests(F fixture) : IClassFixture<F>
{
    private const string Effects =
        "<a:solidFill><a:srgbClr val=\"336699\"/></a:solidFill>"
        + "<a:effectLst><a:glow rad=\"63500\"><a:srgbClr val=\"FFC000\"/></a:glow><a:outerShdw blurRad=\"50800\" dist=\"38100\" dir=\"2700000\"><a:srgbClr val=\"000000\"><a:alpha val=\"40000\"/></a:srgbClr></a:outerShdw><a:softEdge rad=\"12700\"/></a:effectLst>";

    private static TextElement Text(Presentation deck) => deck.Slides[0].Elements.OfType<TextElement>().Single(element => element.Text.PlainText == "Text");

    [Fact]
    public void A_filled_text_rectangle_keeps_its_effects_and_name_through_pptx_and_odp()
    {
        var read = Text(fixture.Foreign(F.Box(40, "Shadow", Effects)));
        Assert.Equal("Shadow", read.Name);
        var look = read.Backdrop!.Style;
        Assert.True(look.Shadow.Enabled);
        Assert.True(look.Glow.Enabled);
        Assert.True(look.SoftEdge.Value > 0);
        Assert.Equal("#336699", look.Fill.ColorHex, ignoreCase: true);

        var deck = fixture.Foreign(F.Box(40, "Shadow", Effects));
        var pptx = Text(fixture.ThroughPptx(deck, out var xml));
        Assert.Contains("effectLst", xml, StringComparison.Ordinal);
        Assert.Contains("name=\"Shadow\"", xml, StringComparison.Ordinal);
        Assert.True(pptx.Backdrop!.Style.Glow.Enabled);

        var odp = Text(fixture.ThroughOdp(deck));
        Assert.Equal("Shadow", odp.Name);
        Assert.True(odp.Backdrop!.Style.Shadow.Enabled);
        Assert.True(odp.Backdrop.Style.Glow.Enabled);
    }

    [Fact]
    public void A_text_box_with_effects_and_no_fill_still_keeps_them()
    {
        var read = Text(fixture.Foreign(F.Box(41, "Glow", "<a:noFill/><a:effectLst><a:glow rad=\"63500\"><a:srgbClr val=\"FFC000\"/></a:glow></a:effectLst>", textBox: true)));
        Assert.NotNull(read.Backdrop);
        Assert.True(read.Backdrop!.Style.Glow.Enabled);
        Assert.False(read.Backdrop.Fill.IsVisible);
    }

    [Fact]
    public void Odp_text_frames_keep_their_own_anchoring_under_a_backdrop()
    {
        var deck = fixture.Foreign(F.Box(42, "Top", "<a:solidFill><a:srgbClr val=\"336699\"/></a:solidFill>", "<a:bodyPr anchor=\"t\"/>"));
        fixture.ThroughOdp(deck, out var xml);
        var graphic = System.Text.RegularExpressions.Regex.Matches(xml, "style:family=\"graphic\"><style:graphic-properties[^>]*draw:textarea-vertical-align=\"(\\w+)\"")
            .Select(match => match.Groups[1].Value).ToList();
        Assert.Contains("top", graphic);
        Assert.DoesNotContain("middle", graphic);
    }

    [Fact]
    public void Alt_text_of_a_text_box_crosses_both_formats()
    {
        var deck = fixture.Empty();
        var slide = deck.Slides[0];
        slide.Add(new TextElement
        {
            Id = deck.NextId(),
            Bounds = new PulseOffice.Foundation.Units.DocumentRect(PulseOffice.Foundation.Units.Twip.FromCentimeters(1), PulseOffice.Foundation.Units.Twip.FromCentimeters(1),
                PulseOffice.Foundation.Units.Twip.FromCentimeters(5), PulseOffice.Foundation.Units.Twip.FromCentimeters(2)),
            Text = new PulseOffice.Text.Rich.RichText(PulseOffice.Text.Rich.PlaceholderRole.Free, []).WithPlainText("Text"),
            Name = "Caption",
            Title = "Title",
            Description = "Described",
            Backdrop = new TextBackdrop(ShapeKind.Rectangle, ShapeStyle.Default with { Line = ShapeLine.None, InnerShadow = ShapeShadow.InnerDefault with { Enabled = true } }),
        });

        foreach (var crossed in new[] { fixture.ThroughPptx(deck), fixture.ThroughOdp(deck) })
        {
            var text = Text(crossed);
            Assert.Equal("Caption", text.Name);
            Assert.Equal("Title", text.Title);
            Assert.Equal("Described", text.Description);
            Assert.True(text.Backdrop!.Style.InnerShadow.Enabled);
        }
    }
}
