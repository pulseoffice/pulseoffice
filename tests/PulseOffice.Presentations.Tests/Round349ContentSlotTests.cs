using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round349ContentSlotTests
{
    private readonly ContentSlots _slots = new(new FreeAreaPlacement());
    private readonly DocumentSize _page = new(new Twip(16000), new Twip(9000));
    private readonly DocumentSize _chart = new(new Twip(6800), new Twip(4500));

    [Fact]
    public void An_object_takes_the_empty_content_placeholder()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        var body = new TextElement { Id = "body", Text = RichText.Empty(PlaceholderRole.Body), Bounds = new DocumentRect(new Twip(800), new Twip(2000), new Twip(14000), new Twip(6000)) };
        slide.Add(body);

        Assert.Same(body, _slots.For(slide, _page, _chart).Placeholder);
    }

    [Fact]
    public void Without_room_for_its_size_an_object_is_shrunk_into_a_free_area_rather_than_laid_over_the_placeholders()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(new TextElement { Id = "title", Text = new RichText(PlaceholderRole.Title, [new TextParagraph("T")]), Bounds = new DocumentRect(new Twip(1200), new Twip(2800), new Twip(13600), new Twip(1900)) });
        slide.Add(new TextElement { Id = "subtitle", Text = RichText.Empty(PlaceholderRole.Subtitle), Bounds = new DocumentRect(new Twip(2400), new Twip(5000), new Twip(11200), new Twip(1300)) });

        var slot = _slots.For(slide, _page, _chart);

        Assert.Null(slot.Placeholder);
        Assert.All(slide.Elements, element => Assert.False(element.Bounds.IntersectsWith(slot.Bounds)));
    }
}
