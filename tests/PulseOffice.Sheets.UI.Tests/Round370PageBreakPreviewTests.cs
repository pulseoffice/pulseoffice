using Avalonia;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.GridParts.Painting;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round370PageBreakPreviewTests
{
    [Fact]
    public void The_page_watermark_is_large_and_faint_even_on_a_short_page()
    {
        var shortPage = new Rect(0, 0, 400, 120);

        Assert.True(GridOverlayPainter.PageWatermarkSize(shortPage) >= 40);
        Assert.True(GridOverlayPainter.PageWatermarkOpacity <= 0.25);
    }

    [Theory]
    [InlineData(SheetGridView.PrintAreaSide.Bottom, 15, "A1:E15")]
    [InlineData(SheetGridView.PrintAreaSide.Right, 7, "A1:G11")]
    [InlineData(SheetGridView.PrintAreaSide.Top, 2, "A3:E11")]
    [InlineData(SheetGridView.PrintAreaSide.Left, 1, "B1:E11")]
    public void Dragging_a_print_area_edge_resizes_that_side(SheetGridView.PrintAreaSide side, int to, string expected)
    {
        Assert.True(CellRange.TryParseA1("A1:E11", out var area));
        var resize = new SheetGridView.PrintAreaResize(new SheetGridView.PrintAreaEdge(0, area, side), to);

        Assert.Equal(expected, resize.Resized()!.Value.ToString());
    }

    [Fact]
    public void An_edge_dragged_past_the_opposite_side_gives_no_area()
    {
        Assert.True(CellRange.TryParseA1("A3:E11", out var area));

        Assert.Null(new SheetGridView.PrintAreaResize(new SheetGridView.PrintAreaEdge(0, area, SheetGridView.PrintAreaSide.Bottom), 1).Resized());
    }
}
