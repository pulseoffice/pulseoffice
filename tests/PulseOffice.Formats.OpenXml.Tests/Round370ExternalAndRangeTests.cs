using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round370ExternalAndRangeTests
{
    private static Workbook Book()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        Assert.True(CellRange.TryParseA1("D2:D25", out var range));
        sheet.Protection = new SheetProtection
        {
            IsEnabled = true,
            AllowedRanges = [new AllowedEditRange("Mengen", [range]), new AllowedEditRange("Preise", [new CellRange(new CellAddress(0, 5), new CellAddress(0, 5))], new PortableProtectionKeys().Create("pw"))],
        };
        var cached = workbook.ExternalBooks.Book("/data/prot.xlsx").Sheet("Tabelle1");
        cached.Cells[new CellAddress(1, 3)] = CellValue.Number(10);
        cached.Cells[new CellAddress(2, 3)] = CellValue.Text("x");
        sheet[new CellAddress(1, 6)] = new Cell { Formula = "='[/data/prot.xlsx]Tabelle1'.$D$2*2", Value = CellValue.Number(20) };
        return workbook;
    }

    private static Workbook RoundTrip(Workbook workbook, bool xlsx)
    {
        using var stream = new MemoryStream();
        if (xlsx) new XlsxWriter().Write(workbook, stream);
        else new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var read = xlsx ? new XlsxReader().Read(stream) : new OdsReader().Read(stream);
        Assert.True(read.Succeeded, string.Join("; ", read.Diagnostics));
        return read.Value!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Allowed_edit_ranges_cross_the_format_with_their_passwords(bool xlsx)
    {
        var ranges = RoundTrip(Book(), xlsx).Sheets[0].Protection.AllowedRanges;

        Assert.Equal(["Mengen", "Preise"], ranges.Select(range => range.Title));
        Assert.Equal("D2:D25", ranges[0].Ranges.Single().ToString());
        Assert.Null(ranges[0].PasswordHash);
        Assert.True(ranges[1].Accepts("pw"));
        Assert.False(ranges[1].Accepts("other"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void External_references_keep_the_file_and_the_cached_values(bool xlsx)
    {
        var read = RoundTrip(Book(), xlsx);

        var formula = read.Sheets[0][new CellAddress(1, 6)].Formula!;
        Assert.Contains("prot.xlsx]Tabelle1'", formula, StringComparison.Ordinal);
        Assert.DoesNotContain("[1]", formula, StringComparison.Ordinal);
        var book = Assert.Single(read.ExternalBooks.All);
        Assert.Equal(10, book.Find("Tabelle1")!.ValueAt(new CellAddress(1, 3)).AsNumber());
        Assert.Equal("x", book.Find("Tabelle1")!.ValueAt(new CellAddress(2, 3)).ToString());
    }

    [Fact]
    public void Xlsx_writes_an_indexed_formula_and_an_external_link_part()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Book(), stream);
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        string Text(string name) => new StreamReader(archive.Entries.First(entry => entry.FullName.Contains(name, StringComparison.Ordinal)).Open()).ReadToEnd();

        Assert.Contains("[1]Tabelle1!$D$2*2", Text("worksheets/sheet"), StringComparison.Ordinal);
        Assert.Contains("externalReference", Text("workbook.xml"), StringComparison.Ordinal);
        Assert.Contains("Tabelle1", Text("externalReferences/externalReference"), StringComparison.Ordinal);
        Assert.Contains("protectedRange", Text("worksheets/sheet"), StringComparison.Ordinal);
    }
}
