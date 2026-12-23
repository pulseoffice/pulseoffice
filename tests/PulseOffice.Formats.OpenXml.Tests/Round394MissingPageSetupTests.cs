using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using ModelValue = PulseOffice.Sheets.Values.CellValue;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round394MissingPageSetupTests
{
    [Fact]
    public void A_sheet_without_page_setup_saves_without_an_invented_header_and_with_the_format_margins()
    {
        var workbook = PulseOffice.Sheets.Workbook.CreateDefault();
        workbook.Sheets[0][new CellAddress(0, 0)] = new PulseOffice.Sheets.Cell { Value = ModelValue.Number(1) };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        using (var document = SpreadsheetDocument.Open(stream, true))
        {
            var worksheet = document.WorkbookPart!.WorksheetParts.First().Worksheet!;
            worksheet.GetFirstChild<PageMargins>()?.Remove();
            worksheet.GetFirstChild<PageSetup>()?.Remove();
            worksheet.GetFirstChild<PrintOptions>()?.Remove();
            worksheet.GetFirstChild<HeaderFooter>()?.Remove();
            worksheet.Save();
        }

        stream.Position = 0;
        var read = new XlsxReader().Read(stream).Require();
        using var saved = new MemoryStream();
        new XlsxWriter().Write(read, saved);
        saved.Position = 0;
        using var reopened = SpreadsheetDocument.Open(saved, false);
        var written = reopened.WorkbookPart!.WorksheetParts.First().Worksheet!;

        Assert.True(string.IsNullOrEmpty(written.GetFirstChild<HeaderFooter>()?.OddHeader?.Text));
        Assert.True(string.IsNullOrEmpty(written.GetFirstChild<HeaderFooter>()?.OddFooter?.Text));
        var margins = written.GetFirstChild<PageMargins>()!;
        Assert.Equal(0.7, margins.Left!.Value, 3);
        Assert.Equal(0.75, margins.Top!.Value, 3);
        Assert.Equal(0.3, margins.Header!.Value, 3);
    }
}
