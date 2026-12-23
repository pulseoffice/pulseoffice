using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round378SheetCursorTests
{
    private static Workbook Through(Workbook source, bool xlsx)
    {
        using var stream = new MemoryStream();
        if (xlsx) new XlsxWriter().Write(source, stream);
        else new OdsWriter().Write(source, stream);
        stream.Position = 0;
        var result = xlsx ? new XlsxReader().Read(stream) : new OdsReader().Read(stream);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        return result.Value!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Active_cell_scroll_position_and_active_sheet_cross_both_formats(bool xlsx)
    {
        var workbook = Workbook.CreateDefault();
        var second = workbook.AddSheet("Second");
        workbook.Sheets[0].Frozen = new FrozenPanes(1, 0);
        workbook.Sheets[0].Cursor = new SheetCursor(new CellAddress(5, 1), CellRange.Single(new CellAddress(5, 1)), new CellAddress(40, 0));
        second.Cursor = new SheetCursor(new CellAddress(2, 3), CellRange.Single(new CellAddress(2, 3)), new CellAddress(0, 2));
        workbook.ActiveSheet = second;

        var read = Through(workbook, xlsx);

        Assert.Equal(new CellAddress(5, 1), read.Sheets[0].Cursor.Active);
        Assert.Equal(new CellAddress(40, 0), read.Sheets[0].Cursor.TopLeft);
        Assert.Equal(new CellAddress(2, 3), read.Sheets[1].Cursor.Active);
        Assert.Equal(new CellAddress(0, 2), read.Sheets[1].Cursor.TopLeft);
        Assert.Equal(1, read.ActiveSheetIndex());
    }

    [Fact]
    public void Xlsx_keeps_a_selected_range_around_the_active_cell()
    {
        var workbook = Workbook.CreateDefault();
        var range = new CellRange(new CellAddress(1, 1), new CellAddress(3, 2));
        workbook.Sheets[0].Cursor = new SheetCursor(new CellAddress(1, 1), range, CellAddress.First);

        Assert.Equal(range, Through(workbook, xlsx: true).Sheets[0].Cursor.Selection);
    }
}
