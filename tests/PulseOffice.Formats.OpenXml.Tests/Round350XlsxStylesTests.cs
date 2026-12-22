using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round350XlsxStylesTests
{
    private static MemoryStream GeneratorWorkbook()
    {
        var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook();
            var styles = book.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new Stylesheet(
                new Fonts(new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }), new Font(new Bold())) { Count = 2 },
                new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 })) { Count = 2 },
                new Borders(new Border()) { Count = 1 },
                new CellStyleFormats(new CellFormat { FontId = 0 }, new CellFormat { FontId = 0 }) { Count = 2 },
                new CellFormats(new CellFormat { FontId = 0 }, new CellFormat { FontId = 1, ApplyFont = true }) { Count = 2 },
                new CellStyles(new CellStyle { Name = "Normal", FormatId = 0, BuiltinId = 0 }, new CellStyle { Name = "Good", FormatId = 1, BuiltinId = 26 }) { Count = 2 });
            var sheet = book.AddNewPart<WorksheetPart>();
            sheet.Worksheet = new Worksheet(
                new Columns(new Column { Min = 1, Max = 1, Width = 18, CustomWidth = true }),
                new SheetData(new Row(new Cell { CellReference = "A1", StyleIndex = 1, DataType = CellValues.InlineString, InlineString = new InlineString(new DocumentFormat.OpenXml.Spreadsheet.Text("Region")) }) { RowIndex = 1 }));
            book.Workbook.AppendChild(new DocumentFormat.OpenXml.Spreadsheet.Sheets(new Sheet { Id = book.GetIdOfPart(sheet), SheetId = 1, Name = "Data" }));
        }

        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void A_generator_file_keeps_its_default_font_column_widths_theme_and_built_in_styles_on_save()
    {
        using var source = GeneratorWorkbook();
        var workbook = new XlsxReader().Read(source).Value!;
        var sheet = workbook.Sheets[0];
        Assert.Equal(11, workbook.Styles.Get(sheet.StyleIdAt(CellAddress.First)).Font.Size);

        using var saved = new MemoryStream();
        new XlsxWriter().Write(workbook, saved);
        saved.Position = 0;
        using var document = SpreadsheetDocument.Open(saved, false);
        var book = document.WorkbookPart!;
        var stylesheet = book.WorkbookStylesPart!.Stylesheet!;

        Assert.Equal(11, stylesheet.Fonts!.Elements<Font>().First().FontSize!.Val!.Value);
        Assert.Equal(18, book.WorksheetParts.Single().Worksheet!.Descendants<Column>().First(column => column.Min!.Value == 1).Width!.Value, 1);
        Assert.NotNull(book.ThemePart?.Theme);
        Assert.Contains(stylesheet.CellStyles!.Elements<CellStyle>(), style => style.Name == "Good" && style.BuiltinId?.Value == 26);
    }
}
