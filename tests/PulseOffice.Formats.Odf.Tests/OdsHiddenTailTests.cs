using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdsHiddenTailTests
{
    [Fact]
    public void A_hidden_tail_down_to_the_sheet_end_is_written_as_few_repeated_rows_and_read_back()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Number(1));
        sheet.Layout.HideRows(3, CellAddress.MaxRows - 1);
        sheet.RowBreaks.Add(100_000);

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        using (var content = archive.GetEntry("content.xml")!.Open())
        {
            var rows = XDocument.Load(content).Descendants(XName.Get("table-row", "urn:oasis:names:tc:opendocument:xmlns:table:1.0")).Count();
            Assert.InRange(rows, 1, 12);
        }
        stream.Position = 0;
        var back = new OdsReader().Read(stream).Value!.Sheets[0];

        Assert.False(back.Layout.IsRowHidden(2));
        Assert.True(back.Layout.IsRowHidden(3));
        Assert.True(back.Layout.IsRowHidden(100_000));
        Assert.True(back.Layout.IsRowHidden(CellAddress.MaxRows - 1));
        Assert.Contains(100_000, back.RowBreaks);
    }
}
