using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round378OdsExternalCacheTests
{
    [Fact]
    public void Ods_writes_external_caches_as_hidden_linked_tables_and_reads_them_back()
    {
        var workbook = Workbook.CreateDefault();
        var cached = workbook.ExternalBooks.Book("f2.xlsx").Sheet("Foglio1");
        cached.Cells[new CellAddress(0, 0)] = CellValue.Number(3);
        cached.Cells[new CellAddress(2, 1)] = CellValue.Text("x");
        cached.Cells[new CellAddress(3, 0)] = CellValue.FromError(CellError.NotAvailable);
        workbook.Sheets[0][new CellAddress(0, 1)] = new Cell { Formula = "='[f2.xlsx]Foglio1'.A1*10", Value = CellValue.Number(30) };

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            var content = new StreamReader(archive.GetEntry("content.xml")!.Open()).ReadToEnd();
            Assert.Contains("table:name=\"'f2.xlsx'#$Foglio1\"", content, StringComparison.Ordinal);
            Assert.Contains("table:mode=\"copy-results-only\"", content, StringComparison.Ordinal);
        }
        stream.Position = 0;
        var read = new OdsReader().Read(stream).Value!;

        Assert.Single(read.Sheets);
        var sheet = Assert.Single(read.ExternalBooks.All).Find("Foglio1")!;
        Assert.Equal(3, sheet.ValueAt(new CellAddress(0, 0)).AsNumber());
        Assert.Equal("x", sheet.ValueAt(new CellAddress(2, 1)).AsText());
        Assert.Equal(ValueKind.Error, sheet.ValueAt(new CellAddress(3, 0)).Kind);
    }
}
