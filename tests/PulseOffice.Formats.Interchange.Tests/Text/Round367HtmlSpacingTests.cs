using System.Text;
using PulseOffice.Documents.Blocks;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests.Text;

public sealed class Round367HtmlSpacingTests
{
    private readonly TextInterchange _formats = new();

    [Fact]
    public void Unset_paragraph_spacing_is_not_left_to_the_browser_and_line_height_is_written()
    {
        var document = _formats.Factory.Create();
        var paragraph = new ParagraphBlock("p1", "Uno");
        paragraph.Content = paragraph.Content with { LineHeight = ParagraphLineHeight.Exact(18) };
        document.Body.Replace([paragraph]);

        var html = Encoding.UTF8.GetString(TextInterchange.Bytes(document, _formats.HtmlWriter));

        Assert.Contains("p,h1,h2,h3,h4,h5,h6{margin-top:0;margin-bottom:0}", html, StringComparison.Ordinal);
        Assert.Contains("line-height:18pt", html, StringComparison.Ordinal);
    }
}
