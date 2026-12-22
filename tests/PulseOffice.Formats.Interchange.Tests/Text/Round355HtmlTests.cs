using System.Text;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests.Text;

public sealed class Round355HtmlTests
{
    private readonly TextInterchange _interchange = new();

    private ParagraphBlock Read(string html, string text) =>
        TextInterchange.Read(Encoding.UTF8.GetBytes(html), _interchange.HtmlReader).Body.Blocks.OfType<ParagraphBlock>().First(block => block.Text == text);

    [Fact]
    public void Body_margins_do_not_become_paragraph_margins()
    {
        var paragraph = Read("<html><body style=\"margin-left:2cm;margin-top:2cm\"><p>Uno</p></body></html>", "Uno");

        Assert.Null(paragraph.Content.MarginLeft);
        Assert.Equal(0, paragraph.Content.SpaceBefore);
    }

    [Fact]
    public void Class_rules_of_a_style_element_apply()
    {
        var paragraph = Read("<html><head><style>/* x */ .big { font-size:16pt; font-weight:bold } p.flush { margin-left:0 }</style></head><body><p class=\"big flush\">Sommario</p></body></html>", "Sommario");

        Assert.All(paragraph.Content.Runs, run => Assert.True(run.Bold));
        Assert.All(paragraph.Content.Runs, run => Assert.Equal(16, run.FontSize));
    }
}
