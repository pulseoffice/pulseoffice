using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class HeaderObjectBodyWrapTests
{
    private const string Words = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty";

    private static LayoutFixture With(WrapMode wrap, double width, double height, double x, double y, bool footer = false, bool behind = false)
    {
        var f = new LayoutFixture(width: 300, height: 200);
        var style = f.Document.Styles.Page.Find(LayoutFixture.Page)!;
        var region = footer ? style.Footer : style.Header;
        region.Enabled = true;
        region.Default.Replace([new ParagraphBlock("region", new TextParagraph("h") { Runs = [new TextRun("h")] })]);
        f.Document.Objects.Add(new AnchoredObject("logo", new ParagraphAnchor("region"), new TextBoxContent(new BlockContainer()) { AutoGrowHeight = false }, new DocumentSize(Twip.FromPoints(width), Twip.FromPoints(height)))
        {
            Wrap = wrap,
            InBackground = behind,
            Placement = new ObjectPlacement(Twip.FromPoints(x), Twip.FromPoints(y)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page },
        });
        f.Add(Words);
        f.Add(Words, paragraph => paragraph with { PageBreakBefore = true });
        return f;
    }

    private static IEnumerable<LineBox> Crossing(PageBox page) =>
        page.Lines.Where(line => new LayoutRect(line.Left, line.Top, line.Line.Width, line.Line.Height).Intersects(page.AllObjects.Single().Bounds));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Body_text_flows_beside_an_object_of_the_header_or_footer_on_every_page(bool footer)
    {
        var pages = With(WrapMode.Parallel, 100, 130, 0, footer ? 15 : 0, footer).Layout().Pages;

        Assert.True(pages.Count >= 2);
        Assert.All(pages.Take(2), page => Assert.Empty(Crossing(page)));
        Assert.All(pages.Take(2), page => Assert.Contains(page.Lines, line => line.Left >= 100));
    }

    [Fact]
    public void Text_starts_below_an_object_that_lets_nothing_beside_it()
    {
        var page = With(WrapMode.TopAndBottom, 100, 80, 0, 0).Layout().Pages[0];

        Assert.All(page.Lines, line => Assert.True(line.Top >= 80));
    }

    [Theory]
    [InlineData(WrapMode.Through, false)]
    [InlineData(WrapMode.Parallel, true)]
    public void Text_ignores_an_object_it_runs_through_or_that_lies_behind(WrapMode wrap, bool behind)
    {
        var page = With(wrap, 100, 130, 0, 0, behind: behind).Layout().Pages[0];

        Assert.NotEmpty(Crossing(page));
    }

    [Fact]
    public void An_object_that_covers_the_page_does_not_push_the_text_away()
    {
        var pages = With(WrapMode.Parallel, 300, 170, 0, 30).Layout().Pages;

        Assert.True(pages.Count <= 4);
        Assert.True(pages[0].Lines.Count > 1);
    }
}
