using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round382FormulaCellStyleTests
{
    private static readonly XNamespace Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";

    [Fact]
    public void An_unstyled_formula_cell_names_the_default_style_so_other_readers_keep_its_cached_result()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("S");
        sheet[CellAddress.First] = new Cell { Value = CellValue.Number(40), Formula = "=2*20" };
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);

        using (var zip = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read))
        using (var reader = zip.GetEntry("content.xml")!.Open())
        {
            var cell = XDocument.Load(reader).Descendants(Table + "table-cell").First(element => element.Attribute(Table + "formula") is not null);
            Assert.Equal("Default", (string?)cell.Attribute(Table + "style-name"));
        }
        stream.Position = 0;
        var read = new OdsReader().Read(stream).Value!.Sheets[0][CellAddress.First];
        Assert.False(read.ExplicitStyle);
        Assert.Equal(40d, read.Value.AsNumber());
    }
}
