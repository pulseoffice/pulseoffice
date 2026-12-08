using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class LinkStyleFallbackTests
{
    [Fact]
    public void A_link_in_a_document_without_the_link_style_is_still_drawn_as_a_link()
    {
        var resolver = new StyleResolver();
        var run = resolver.EffectiveRun(new StyleSheet(), new TextParagraph("x"), new TextRun("x") { Hyperlink = "https://example.org" });

        Assert.True(run.Underline);
        Assert.Equal((uint?)DefaultLinkCharacter.Color, run.Color);
    }
}
