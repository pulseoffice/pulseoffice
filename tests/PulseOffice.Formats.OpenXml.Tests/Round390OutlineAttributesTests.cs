using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round390OutlineAttributesTests
{
    [Fact]
    public void Xlsx_declares_the_outline_depth_and_marks_the_summary_after_a_collapsed_group()
    {
        var workbook = new PulseOffice.Sheets.Workbook();
        var sheet = workbook.AddSheet("S");
        sheet.RowGroups.Add(new OutlineGroup { First = 1, Last = 2, Level = 1, IsCollapsed = true });
        sheet.RowGroups.Add(new OutlineGroup { First = 1, Last = 1, Level = 2 });
        sheet.ColumnGroups.Add(new OutlineGroup { First = 2, Last = 3, Level = 1, IsCollapsed = true });
        sheet.OutlineSummary = new OutlineSummary(Below: true, Right: false);

        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using var package = SpreadsheetDocument.Open(stream, false);
        var worksheet = package.WorkbookPart!.WorksheetParts.Single().Worksheet!;

        var format = worksheet.GetFirstChild<SheetFormatProperties>()!;
        Assert.Equal(2, (int)format.OutlineLevelRow!.Value);
        Assert.Equal(1, (int)format.OutlineLevelColumn!.Value);
        Assert.True(worksheet.Descendants<Row>().Single(row => row.RowIndex!.Value == 4).Collapsed!.Value);
        Assert.True(worksheet.Descendants<Column>().Single(column => column.Min!.Value == 2).Collapsed!.Value);
    }
}
