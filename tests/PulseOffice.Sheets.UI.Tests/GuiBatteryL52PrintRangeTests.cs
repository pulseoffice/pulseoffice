using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.Dialogs;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuiBatteryL52PrintRangeTests
{
    [Fact]
    public void Two_print_areas_shown_in_page_setup_read_back_as_a_valid_range_list()
    {
        var workbook = Workbook.CreateDefault();
        CellRange[] areas = [new CellRange(new CellAddress(0, 0), new CellAddress(4, 2)), new CellRange(new CellAddress(9, 0), new CellAddress(11, 1))];
        var shown = string.Join("; ", areas.Select(range => range.ToString()));

        var read = new SheetReferenceReader(new SheetRangeReferences()).Read(workbook, shown, 0, ReferenceShape.RangeList);

        Assert.Equal(areas, read!.Select(reference => reference.Range));
    }
}
