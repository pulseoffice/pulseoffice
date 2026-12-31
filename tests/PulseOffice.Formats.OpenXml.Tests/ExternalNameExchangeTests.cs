using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets.Addressing;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using Xunit;
using Book = PulseOffice.Sheets.Workbook;
using BookCell = PulseOffice.Sheets.Cell;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class ExternalNameExchangeTests
{
    private static readonly string[] Formulas =
        ["='[data/src.xlsx]'.Rate", "='[data/src.xlsx]My prices'.Local.Rate", "=SUM('[data/src.xlsx]My prices'.$D:$D)", "=SUM('[data/src.xlsx]My prices'.2:3)"];

    private static Book Linked()
    {
        var workbook = Book.CreateDefault();
        for (var row = 0; row < Formulas.Length; row++) workbook.Sheets[0][new CellAddress(row, 0)] = new BookCell { Formula = Formulas[row], Value = CellValue.Number(row) };
        workbook.DefineName(new PulseOffice.Sheets.DefinedName("Mine", "'[data/src.xlsx]My prices'.$D$1"));
        var book = workbook.ExternalBooks.Book("data/src.xlsx");
        book.Sheet("My prices").Cells[new CellAddress(0, 3)] = CellValue.Number(10);
        book.Names["Rate"] = "'My prices'.$D$1";
        book.Names["My prices!Local.Rate"] = "'My prices'.$D$1*2";
        return workbook;
    }

    private static void Check(Book read)
    {
        Assert.Equal(Formulas, Enumerable.Range(0, Formulas.Length).Select(row => read.Sheets[0][new CellAddress(row, 0)].Formula));
        Assert.Equal("'[data/src.xlsx]My prices'.$D$1", read.FindName("Mine")!.Expression);
        var book = read.ExternalBooks.Find("data/src.xlsx")!;
        Assert.Equal("'My prices'.$D$1", book.FindName(null, "Rate"));
        Assert.Equal("'My prices'.$D$1*2", book.FindName("My prices", "Local.Rate"));
    }

    [Fact]
    public void Names_and_whole_columns_of_another_workbook_cross_XLSX_natively()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Linked(), stream);
        stream.Position = 0;
        using (var package = SpreadsheetDocument.Open(stream, false))
        {
            var sheet = package.WorkbookPart!.WorksheetParts.First().Worksheet!;
            Assert.Equal(["[1]!Rate", "'[1]My prices'!Local.Rate", "SUM('[1]My prices'!$D:$D)", "SUM('[1]My prices'!2:3)"],
                sheet.Descendants<CellFormula>().Select(formula => formula.Text));
            Assert.Equal("'[1]My prices'!$D$1", package.WorkbookPart.Workbook!.DefinedNames!.Elements<DefinedName>().Single().Text);
            var book = package.WorkbookPart.ExternalWorkbookParts.Single().ExternalLink!.GetFirstChild<ExternalBook>()!;
            Assert.Equal(["Rate", "Local.Rate"], book.ExternalDefinedNames!.Elements<ExternalDefinedName>().Select(name => name.Name!.Value));
        }
        stream.Position = 0;
        Check(new XlsxReader().Read(stream).Value!);
    }

    [Fact]
    public void Names_and_whole_columns_of_another_workbook_cross_ODS()
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Linked(), stream);
        stream.Position = 0;
        Check(new OdsReader().Read(stream).Value!);
    }

    [Theory]
    [InlineData("of:=['file:///a/src.ods'#$$'Rate']*2", "='[file:///a/src.ods]'.Rate*2")]
    [InlineData("of:='src.ods'#Rate", "='[src.ods]'.Rate")]
    [InlineData("of:=SUM(['src.ods'#$'My prices'.A$1:.A$1048576])", "=SUM('[src.ods]My prices'.A$1:A$1048576)")]
    public void Names_and_columns_written_by_other_applications_are_read(string file, string expected) =>
        Assert.Equal(expected, new OdfFormulaSyntax().ToInternal(file));

    [Fact]
    public void Names_are_written_as_other_applications_read_them() =>
        Assert.Equal("of:=['src.ods'#$$'Rate']*2", new OdfFormulaSyntax().ToOdf("='[src.ods]'.Rate*2"));
}
