using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class SheetUsedAreaVisibilityTests
{
    [Fact]
    public void Everything_beyond_the_data_is_hidden_and_show_all_brings_it_back_except_filtered_rows()
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        sheet.SetValue(new CellAddress(4, 2), CellValue.Number(1));
        sheet.Layout.ApplyFilteredRows([1]);
        var visibility = new SheetUsedAreaVisibility();

        Assert.True(visibility.HideOutside(sheet));
        Assert.False(sheet.Layout.IsRowHidden(4));
        Assert.True(sheet.Layout.IsRowHidden(5));
        Assert.True(sheet.Layout.IsRowHidden(CellAddress.MaxRows - 1));
        Assert.False(sheet.Layout.IsColumnHidden(2));
        Assert.True(sheet.Layout.IsColumnHidden(3));

        visibility.ShowAll(sheet);

        Assert.False(sheet.Layout.IsRowHidden(5));
        Assert.False(sheet.Layout.IsColumnHidden(CellAddress.MaxColumns - 1));
        Assert.True(sheet.Layout.IsRowHidden(1));
    }

    [Fact]
    public void An_empty_sheet_hides_nothing()
    {
        var sheet = Workbook.CreateDefault().Sheets[0];

        Assert.False(new SheetUsedAreaVisibility().HideOutside(sheet));
        Assert.False(sheet.Layout.IsRowHidden(0));
    }
}
