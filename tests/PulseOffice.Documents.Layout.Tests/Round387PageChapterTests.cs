using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round387PageChapterTests
{
    private string Text(LineBox line) => string.Concat(line.Line.Runs.Where(run => run.Kind == GlyphRunKind.Text).Select(run => run.Text)).TrimEnd();

    [Fact]
    public void A_chapter_field_in_the_footer_shows_the_heading_of_each_page()
    {
        var f = new LayoutFixture(width: 200, height: 48);
        var style = f.Document.Styles.Page.Find(LayoutFixture.Page)!;
        style.Footer.Enabled = true;
        style.Footer.Spacing = Twip.Zero;
        style.Footer.Default.Add(new Blocks.ParagraphBlock(f.Document.NextId("h"),
            new TextParagraph(string.Empty).WithRuns([new TextRun("?") { Field = TextFieldKind.Chapter }])));
        f.Add("Uno", paragraph => paragraph with { OutlineLevel = 1 });
        f.Add("riga");
        f.Add("riga");
        f.Add("Due", paragraph => paragraph with { OutlineLevel = 1 });
        for (var i = 0; i < 5; i++) f.Add("riga");

        var layout = f.Layout();

        Assert.Equal(3, layout.Pages.Count);
        Assert.Equal(["Uno", "Due", "Due"], layout.Pages.Select(page => Text(page.Footer!.Lines.Single())));
    }
}
