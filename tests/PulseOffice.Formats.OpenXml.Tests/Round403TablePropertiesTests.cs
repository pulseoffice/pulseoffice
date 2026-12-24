using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Document.Tables;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;
using X = DocumentFormat.OpenXml.Spreadsheet;

namespace PulseOffice.Formats.OpenXml.Tests;

public class Round403TablePropertiesTests
{
    private static Workbook Book()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        string[] heads = ["Vendite", "Costi", "Margine"];
        for (var column = 0; column < 3; column++) sheet[new CellAddress(0, column)] = new Cell { Value = CellValue.Text(heads[column]) };
        for (var row = 1; row <= 2; row++)
        {
            sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Number(row * 10) };
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(row) };
            sheet[new CellAddress(row, 2)] = new Cell { Formula = $"=A{row + 1}-B{row + 1}" };
        }
        sheet[new CellAddress(3, 0)] = new Cell { Value = CellValue.Text("Totale") };
        sheet[new CellAddress(3, 1)] = new Cell { Formula = "=SUBTOTAL(109;B2:B3)" };
        workbook.DatabaseRanges.Define(new DatabaseRange
        {
            Name = "Vendite2026", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(3, 2)),
            HasTotalsRow = true, StyleName = "boxListGreen",
            Banding = new TableBanding { BandedRows = true, FirstColumn = true, LastRow = true },
            CalculatedColumns = [new TableCalculatedColumn(2, "=A2-B2")],
        });
        return workbook;
    }

    private static DatabaseRange RoundTrip(string format, Action<MemoryStream>? inspect = null)
    {
        using var stream = new MemoryStream();
        if (format == "xlsx") new XlsxWriter().Write(Book(), stream);
        else new OdsWriter().Write(Book(), stream);
        inspect?.Invoke(stream);
        stream.Position = 0;
        var result = format == "xlsx" ? new XlsxReader().Read(stream) : new OdsReader().Read(stream);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        return Assert.Single(result.Value!.DatabaseRanges.All);
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData("ods")]
    public void Totals_style_options_and_calculated_columns_survive_both_formats(string format)
    {
        var read = RoundTrip(format);

        Assert.True(read.HasTotalsRow);
        Assert.Equal("boxListGreen", read.StyleName);
        Assert.True(read.Banding?.BandedRows);
        Assert.True(read.Banding?.FirstColumn);
        Assert.False(read.Banding?.BandedColumns);
        Assert.Equal("=A2-B2", read.CalculatedFormula(2)?.Replace(" ", string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void Xlsx_writes_a_built_in_table_style_and_the_calculated_column_formula()
    {
        RoundTrip("xlsx", stream =>
        {
            using var package = SpreadsheetDocument.Open(stream, false);
            var table = package.WorkbookPart!.WorksheetParts.Single().TableDefinitionParts.Single().Table!;
            Assert.Equal("TableStyleMedium7", table.TableStyleInfo!.Name?.Value);
            Assert.True(table.TableStyleInfo.ShowRowStripes?.Value);
            Assert.Equal(1u, table.TotalsRowCount?.Value);
            Assert.Equal("A2-B2", table.TableColumns!.Elements<X.TableColumn>().ElementAt(2).CalculatedColumnFormula?.Text);
        });
    }
}
