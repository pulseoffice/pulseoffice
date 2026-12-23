using System.Globalization;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round389PastedTextTests
{
    [Fact]
    public void Pasted_text_is_recognised_as_typing_with_its_number_format()
    {
        var workbook = new Workbook();
        var snapshot = new SheetClipboard(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")))
            .FromDelimitedText("15%\t1.234,5\t=SUM(B1:B2)", workbook);
        var cells = snapshot.Cells.ToDictionary(entry => entry.Column, entry => entry.Cell);

        Assert.Equal(CellValue.Number(0.15), cells[0].Value);
        Assert.Equal("0%", workbook.NumberFormats.CodeOf(workbook.Styles.Get(cells[0].StyleId).NumberFormatId));
        Assert.Equal(CellValue.Number(1234.5), cells[1].Value);
        Assert.Equal(CellValue.Text("=SUM(B1:B2)"), cells[2].Value);
    }
}
