using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round374LedgerFormatTests
{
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

    [Fact]
    public void Protection_without_a_password_writes_no_empty_key_attributes()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Protection = new SheetProtection
        {
            IsEnabled = true,
            AllowedRanges = [new AllowedEditRange("Open", [new CellRange(new CellAddress(6, 4), new CellAddress(8, 5))])],
        };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        using var zip = new ZipArchive(new MemoryStream(stream.ToArray()));
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = reader.ReadToEnd();

        Assert.Contains("sheetProtection", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("algorithmName=", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("hashValue=", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("saltValue=", xml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_date_columns_of_a_pivot_cache_cross_the_format(bool xlsx)
    {
        var workbook = Workbook.CreateDefault();
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "x",
            Name = "Sales",
            SourceSheet = string.Empty,
            SourceRange = default,
            ExternalSource = new PivotExternalSource
            {
                Kind = PivotExternalKind.Sql,
                DatabaseName = "Sales",
                Command = "SELECT * FROM sales",
                Cache = new PivotRecordCache
                {
                    Headers = ["Day", "Amount"],
                    Records = [[CellValue.Number(46000), CellValue.Number(1)], [CellValue.Number(46001), CellValue.Number(2)]],
                    DateColumns = [0],
                },
            },
            DestinationSheet = workbook.Sheets[0].Name,
            Destination = new CellAddress(0, 4),
            OutputRange = new CellRange(new CellAddress(0, 4), new CellAddress(3, 5)),
            Fields =
            [
                new PivotField { SourceName = "Day", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        });

        var cache = Assert.Single(RoundTrip(workbook, xlsx).Pivots).ExternalSource!.Cache;

        Assert.Equal([0], cache.DateColumns);
        Assert.True(new CachedPivotSource(cache).IsDateColumn(0));
    }
}
