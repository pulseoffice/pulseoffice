using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round357ContentSlotTests
{
    [Fact]
    public void A_pasted_object_keeps_a_gap_from_the_placeholders_around_it()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(new TextElement { Id = "title", Text = new RichText(PlaceholderRole.Title, [new TextParagraph("T")]), Bounds = new DocumentRect(new Twip(1400), new Twip(3500), new Twip(16000), new Twip(1800)) });
        slide.Add(new TextElement { Id = "subtitle", Text = new RichText(PlaceholderRole.Subtitle, [new TextParagraph("S")]), Bounds = new DocumentRect(new Twip(1400), new Twip(5600), new Twip(16000), new Twip(1100)) });

        var spot = new ContentSlots(new FreeAreaPlacement()).FreeArea(slide, new DocumentSize(new Twip(19000), new Twip(10800)), new DocumentSize(new Twip(1500), new Twip(800)));

        var gap = Twip.FromCentimeters(0.4).Value;
        Assert.All(slide.Elements, element => Assert.True(
            spot.Top.Value >= element.Bounds.Bottom.Value + gap || spot.Bottom.Value + gap <= element.Bounds.Top.Value
            || spot.Left.Value >= element.Bounds.Right.Value + gap || spot.Right.Value + gap <= element.Bounds.Left.Value));
    }
}
