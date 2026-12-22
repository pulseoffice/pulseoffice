using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round356OutlineTests
{
    [Fact]
    public void The_outline_lists_every_text_placeholder_of_a_comparison_slide()
    {
        var master = new MasterFactory().CreateStandard(new ThemeCatalog().Default);
        var slide = new SlideFactory().Create("s", master, SlideLayout.Comparison);
        var bodies = new OutlinePlaceholders().Of(slide);
        Assert.Equal(4, bodies.Count);
        var words = new[] { "Solare", "Costo basso", "Eolico", "Vento" };
        for (var index = 0; index < bodies.Count; index++)
            slide.Replace(bodies[index] with { Text = bodies[index].Text with { Paragraphs = [new TextParagraph(words[index])] } });

        var text = new DeckOutlineText().Render([slide]);

        Assert.All(words, word => Assert.Contains(word, text));
    }

    [Fact]
    public void Outline_lines_go_back_to_the_placeholders_they_came_from()
    {
        var master = new MasterFactory().CreateStandard(new ThemeCatalog().Default);
        var slide = new SlideFactory().Create("s", master, SlideLayout.TwoContent);
        var outline = new OutlinePlaceholders();
        var bodies = outline.Of(slide);
        slide.Replace(bodies[0] with { Text = bodies[0].Text with { Paragraphs = [new TextParagraph("a"), new TextParagraph("b")] } });

        var split = outline.Split(slide, ["a", "b", "c"]);

        Assert.Equal(["a", "b"], split[0].Lines);
        Assert.Equal(["c"], split[1].Lines);
    }
}
