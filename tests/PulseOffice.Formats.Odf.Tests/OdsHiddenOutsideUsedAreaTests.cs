using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public class OdsHiddenOutsideUsedAreaTests
{
    [Fact]
    public void Rows_and_columns_hidden_to_the_end_come_back_hidden()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(2, 1), CellValue.Number(1));
        sheet.Layout.HideRows(3, CellAddress.MaxRows - 1);
        sheet.Layout.HideColumns(2, CellAddress.MaxColumns - 1);

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var layout = new OdsReader().Read(stream).Value!.Sheets[0].Layout;

        Assert.False(layout.IsRowHidden(2));
        Assert.True(layout.IsRowHidden(3));
        Assert.True(layout.IsRowHidden(CellAddress.MaxRows - 1));
        Assert.False(layout.IsColumnHidden(1));
        Assert.True(layout.IsColumnHidden(CellAddress.MaxColumns - 1));
    }
}
