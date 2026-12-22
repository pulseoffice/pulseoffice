using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class SheetObjectSpotTests
{
    private static readonly DocumentSize Box = new(Twip.FromCentimeters(5), Twip.FromCentimeters(1.5));

    [Fact]
    public void A_new_box_avoids_the_data_under_the_selection_and_stays_in_view()
    {
        var sheet = new Worksheet("Sheet1");
        for (var row = 0; row < 3; row++)
            for (var column = 0; column < 4; column++)
                sheet.SetValue(new CellAddress(row, column), CellValue.Number(1));
        var visible = new VisibleRange(0, 30, 0, 12);

        var spot = new FreeSheetObjectSpot().For(sheet, CellRange.Single(new CellAddress(0, 3)), visible, Box);

        Assert.True(visible.Contains(spot));
        Assert.True(spot.Column >= 4 || spot.Row >= 3);
    }

    [Fact]
    public void A_selection_scrolled_out_of_view_places_the_box_in_the_visible_area()
    {
        var spot = new FreeSheetObjectSpot().For(new Worksheet("Sheet1"), CellRange.Single(new CellAddress(500, 0)), new VisibleRange(0, 30, 0, 12), Box);

        Assert.Equal(new CellAddress(0, 0), spot);
    }
}
