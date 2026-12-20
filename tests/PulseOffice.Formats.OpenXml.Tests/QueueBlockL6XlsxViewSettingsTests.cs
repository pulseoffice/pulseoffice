using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Workbook = PulseOffice.Sheets.Workbook;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class QueueBlockL6XlsxViewSettingsTests
{
    [Fact]
    public void Formulas_headers_and_sheet_tabs_cross_xlsx()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].ShowFormulas = true;
        workbook.Sheets[0].ShowHeaders = false;
        workbook.ShowSheetTabs = false;
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);

        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            var view = document.WorkbookPart!.WorksheetParts.Single().Worksheet!.GetFirstChild<SheetViews>()!.GetFirstChild<SheetView>()!;
            Assert.Equal((true, false), (view.ShowFormulas!.Value, view.ShowRowColHeaders!.Value));
            Assert.False(document.WorkbookPart.Workbook!.BookViews!.GetFirstChild<WorkbookView>()!.ShowSheetTabs!.Value);
        }

        stream.Position = 0;
        var read = new XlsxReader().Read(stream).Value!;
        Assert.Equal((true, false, false), (read.Sheets[0].ShowFormulas, read.Sheets[0].ShowHeaders, read.ShowSheetTabs));
    }
}
