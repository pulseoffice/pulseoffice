using System.IO.Compression;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;
using X = DocumentFormat.OpenXml.Spreadsheet;

namespace PulseOffice.Formats.OpenXml.Tests;

public class Round407LedgerFileTests
{
    private static Workbook RoundTrip(Workbook workbook, string format, Action<MemoryStream>? inspect = null)
    {
        using var stream = new MemoryStream();
        if (format == "xlsx") new XlsxWriter().Write(workbook, stream);
        else new OdsWriter().Write(workbook, stream);
        inspect?.Invoke(stream);
        stream.Position = 0;
        var result = format == "xlsx" ? new XlsxReader().Read(stream) : new OdsReader().Read(stream);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        return result.Value!;
    }

    private static Workbook Table(bool totals, IReadOnlyList<TableTotal>? hidden = null)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        string[] heads = ["Mese", "Vendite", "Costi"];
        for (var column = 0; column < 3; column++) sheet[new CellAddress(0, column)] = new Cell { Value = CellValue.Text(heads[column]) };
        for (var row = 1; row <= 2; row++)
        {
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(row * 10) };
            sheet[new CellAddress(row, 2)] = new Cell { Value = CellValue.Number(row) };
        }
        if (totals)
        {
            sheet[new CellAddress(3, 0)] = new Cell { Value = CellValue.Text("Totale") };
            sheet[new CellAddress(3, 1)] = new Cell { Formula = "=SUBTOTAL(109;B2:B3)" };
            sheet[new CellAddress(3, 2)] = new Cell { Formula = "=SUBTOTAL(101;Tabella1[Costi])" };
        }
        workbook.DatabaseRanges.Define(new DatabaseRange
        {
            Name = "Tabella1", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(totals ? 3 : 2, 2)),
            HasTotalsRow = totals, HiddenTotals = hidden ?? [],
        });
        return workbook;
    }

    [Fact]
    public void Formula_text_results_are_written_as_formula_strings()
    {
        var workbook = new Workbook();
        workbook.AddSheet("S")[CellAddress.First] = new Cell { Formula = "=\"a\"&\"b\"", Value = CellValue.Text("ab") };
        var read = RoundTrip(workbook, "xlsx", stream =>
        {
            using var package = SpreadsheetDocument.Open(stream, false);
            var cell = package.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<X.Cell>().Single();
            Assert.Equal(X.CellValues.String, cell.DataType?.Value);
            Assert.Equal("ab", cell.CellValue?.Text);
        });
        Assert.Equal("ab", read.Sheets[0].GetValue(CellAddress.First).AsText());
    }

    [Fact]
    public void Ods_formulas_with_xlfn_prefixes_read_as_functions_and_single_as_at()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("S");
        sheet[CellAddress.First] = new Cell { Formula = "=LAMBDA(a;a+1)(4)" };
        sheet[new CellAddress(1, 0)] = new Cell { Formula = "=@B1:B4" };
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
        {
            using var reader = new StreamReader(zip.GetEntry("content.xml")!.Open());
            var content = reader.ReadToEnd();
            Assert.Contains("_xlfn.lambda(_xlpm.a", content, StringComparison.Ordinal);
            Assert.Contains("_xlfn.SINGLE([.B1:.B4])", content, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal("=LAMBDA(_xlpm.a;_xlpm.a+1)(4)", new OdfFormulaSyntax().ToInternal("of:=_xlfn.lambda(_xlpm.a;_xlpm.a+1)(4)"));
        Assert.Equal("=@(B1:B4)", new OdfFormulaSyntax().ToInternal("of:=_xlfn.single([.B1:.B4])"));
        Assert.StartsWith("=MAP(", new OdfFormulaSyntax().ToInternal("of:=_xlfn.map([.B1:.B4];_xlfn.lambda(_xlpm.v;_xlpm.v*2))"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData("ods")]
    public void Manual_mode_save_on_calculation_and_precision_as_shown_survive_both_formats(string format)
    {
        var workbook = new Workbook();
        workbook.AddSheet("S");
        workbook.Calculation = workbook.Calculation with { ManualCalculation = true, CalculatesBeforeSave = false, PrecisionAsShown = true };
        var read = RoundTrip(workbook, format).Calculation;
        Assert.True(read.ManualCalculation);
        Assert.False(read.CalculatesBeforeSave);
        Assert.True(read.PrecisionAsShown);
    }

    [Fact]
    public void Built_in_totals_are_written_and_read_as_totals_row_functions()
    {
        RoundTrip(Table(true), "xlsx", stream =>
        {
            using var package = SpreadsheetDocument.Open(stream, false);
            var columns = package.WorkbookPart!.WorksheetParts.Single().TableDefinitionParts.Single().Table!.TableColumns!.Elements<X.TableColumn>().ToList();
            Assert.Equal("Totale", columns[0].TotalsRowLabel?.Value);
            Assert.Equal(X.TotalsRowFunctionValues.Sum, columns[1].TotalsRowFunction?.Value);
            Assert.Null(columns[1].TotalsRowFormula);
            Assert.Equal(X.TotalsRowFunctionValues.Average, columns[2].TotalsRowFunction?.Value);
        });
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData("ods")]
    public void Hidden_totals_survive_both_formats(string format)
    {
        var read = RoundTrip(Table(false, [new TableTotal(0, Label: "Totale"), new TableTotal(2, Subtotal: 101)]), format);
        var table = Assert.Single(read.DatabaseRanges.All);
        Assert.False(table.HasTotalsRow);
        Assert.Contains(table.HiddenTotals, total => total is { ColumnOffset: 2, Subtotal: 101 });
        Assert.Contains(table.HiddenTotals, total => total is { ColumnOffset: 0, Label: "Totale" });
    }
}
