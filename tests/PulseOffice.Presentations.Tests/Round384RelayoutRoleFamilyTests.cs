using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round384RelayoutRoleFamilyTests
{
    private readonly ISlideFactory _factory = new SlideFactory();

    [Fact]
    public void A_subtitle_flows_into_the_content_placeholder_of_the_new_layout()
    {
        var master = new MasterFactory().CreateStandard(new Theme { Name = "t" });
        var slide = _factory.Create("s", master, SlideLayout.TitleSlide);
        var subtitle = slide.Elements.OfType<TextElement>().Single(text => text.Text.Role == PlaceholderRole.Subtitle);
        slide.Replace(subtitle with { Text = subtitle.Text with { Paragraphs = [new TextParagraph("Sub text")] } });

        var relaid = _factory.Relayout(slide, master, SlideLayout.TitleAndContent);

        var moved = relaid.Elements.OfType<TextElement>().Single(text => text.Id == subtitle.Id);
        Assert.NotEqual(PlaceholderRole.Free, moved.Text.Role);
        Assert.NotEqual(PlaceholderRole.Subtitle, moved.Text.Role);
        Assert.Equal("Sub text", moved.Text.Paragraphs.Single().Text);
        Assert.DoesNotContain(relaid.Elements.OfType<TextElement>(), text => text.Text.Role == PlaceholderRole.Free);
    }
}
