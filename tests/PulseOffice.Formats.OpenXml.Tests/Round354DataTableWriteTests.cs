using System.IO.Compression;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round354DataTableWriteTests
{
    [Fact]
    public void A_one_variable_data_table_omits_the_second_input()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        sheet.SetValue(new CellAddress(29, 1), CellValue.Number(3));
        sheet.SetFormula(new CellAddress(29, 5), "=B30*10");
        for (var row = 30; row <= 32; row++)
        {
            sheet.SetValue(new CellAddress(row, 4), CellValue.Number(row - 29));
            sheet.SetFormula(new CellAddress(row, 5), $"=MULTIPLE.OPERATIONS($F$30;$B$30;$E{row + 1})");
        }
        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(workbook, xlsx);
        xlsx.Position = 0;

        using var archive = new ZipArchive(xlsx, ZipArchiveMode.Read);
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = reader.ReadToEnd();

        Assert.Contains("t=\"dataTable\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("r2=", xml, StringComparison.Ordinal);
        Assert.Contains("dt2D=\"0\"", xml, StringComparison.Ordinal);
    }
}
