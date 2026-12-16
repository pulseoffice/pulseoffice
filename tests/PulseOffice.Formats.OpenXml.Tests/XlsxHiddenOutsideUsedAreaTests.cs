using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public class XlsxHiddenOutsideUsedAreaTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public void Rows_hidden_to_the_end_are_written_as_zero_height_default_and_come_back_hidden()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(2, 1), CellValue.Number(1));
        sheet.Layout.HideRow(1);
        sheet.Layout.HideRows(3, CellAddress.MaxRows - 1);
        sheet.Layout.HideColumns(2, CellAddress.MaxColumns - 1);

        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        using (var entry = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open())
        {
            var document = XDocument.Load(entry);
            Assert.Equal("1", (string?)document.Descendants(Main + "sheetFormatPr").Single().Attribute("zeroHeight"));
            Assert.Equal(3, document.Descendants(Main + "row").Count());
        }

        stream.Position = 0;
        var layout = new XlsxReader().Read(stream).Value!.Sheets[0].Layout;
        Assert.False(layout.IsRowHidden(0));
        Assert.True(layout.IsRowHidden(1));
        Assert.False(layout.IsRowHidden(2));
        Assert.True(layout.IsRowHidden(3));
        Assert.True(layout.IsRowHidden(CellAddress.MaxRows - 1));
        Assert.False(layout.IsColumnHidden(1));
        Assert.True(layout.IsColumnHidden(2));
        Assert.True(layout.IsColumnHidden(CellAddress.MaxColumns - 1));
    }

    [Fact]
    public void Without_a_hidden_tail_no_zero_height_default_is_written()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].SetValue(CellAddress.First, CellValue.Number(1));
        workbook.Sheets[0].Layout.HideRows(3, 10);

        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var entry = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        Assert.Null(XDocument.Load(entry).Descendants(Main + "sheetFormatPr").Single().Attribute("zeroHeight"));
    }
}
