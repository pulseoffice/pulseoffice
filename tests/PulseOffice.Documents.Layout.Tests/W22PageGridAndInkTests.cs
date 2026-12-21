using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class W22PageGridAndInkTests
{
    private static uint? Ink(ShapeFill fill, uint? color = null)
    {
        var fixture = new LayoutFixture();
        var block = fixture.Add("abc", paragraph => paragraph with { Fill = fill, Runs = [new TextRun("abc") { Color = color }] });
        return fixture.Layout().Pages.SelectMany(page => page.Lines).First(line => line.ParagraphId == block.Id).Line.Runs[0].Style?.Color;
    }

    [Fact]
    public void Automatic_text_is_light_on_a_dark_paragraph_fill_and_a_chosen_colour_stays()
    {
        Assert.Equal(0xFFFFFFFFu, Ink(ShapeFill.Default with { Kind = ShapeFillKind.Gradient }));
        Assert.Null(Ink(ShapeFill.FromArgb(0xFFFFF3B0)));
        Assert.Equal(0xFF112233u, Ink(ShapeFill.Default with { Kind = ShapeFillKind.Gradient }, 0xFF112233));
    }

    [Fact]
    public void A_page_with_a_text_grid_carries_it_over_its_text_area()
    {
        var fixture = new LayoutFixture();
        fixture.Add("abc");
        var grid = new PageTextGrid { BaseHeight = 14 };
        fixture.Document.Styles.Page.Find(LayoutFixture.Page)!.TextGrid = grid;

        var page = fixture.Layout().Pages[0];

        var box = Assert.Single(page.Backdrop.OfType<DecorationBox>(), decoration => decoration.Kind == DecorationKind.TextGrid);
        Assert.Equal(grid, box.Grid);
        Assert.Equal(page.Content, box.Bounds);
    }
}
