using System.Text;
using PulseOffice.Documents.Blocks;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests.Text;

public sealed class Round359HtmlParagraphSpacingTests
{
    private readonly TextInterchange _formats = new();

    private List<TextParagraph> Paragraphs(byte[] html) =>
        [.. TextInterchange.Read(html, _formats.HtmlReader).Body.Blocks.OfType<ParagraphBlock>().Select(block => block.Content)];

    [Fact]
    public void Foreign_paragraphs_get_the_browser_default_spacing_unless_the_page_sets_it()
    {
        var paragraphs = Paragraphs(Encoding.UTF8.GetBytes("<style>.tight{margin:0}</style><p>Uno</p><p class=\"tight\">Due</p>"));

        Assert.Equal(12, paragraphs[0].SpaceAfter);
        Assert.Equal(0, paragraphs[1].SpaceAfter);
    }

    [Fact]
    public void Our_own_html_keeps_paragraph_spacing_unset()
    {
        var first = TextInterchange.Read(Encoding.UTF8.GetBytes("<p>Uno</p>"), _formats.HtmlReader);
        var block = first.Body.Blocks.OfType<ParagraphBlock>().First();
        block.Content = block.Content with { SpaceAfter = 0, Explicit = block.Content.Explicit & ~ParagraphOverrides.SpaceAfter };
        var again = Paragraphs(TextInterchange.Bytes(first, _formats.HtmlWriter));

        Assert.False(again[0].Explicit.HasFlag(ParagraphOverrides.SpaceAfter));
    }
}
