using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using Xunit;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using Workbook = PulseOffice.Sheets.Workbook;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class QueueL1AverageFilterTests
{
    [Fact]
    public void An_above_average_filter_crosses_xlsx_and_ods_and_follows_the_data()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(CellAddress.First, CellValue.Text("N"));
        double[] values = [1, 2, 6];
        for (var index = 0; index < values.Length; index++) sheet.SetValue(new CellAddress(index + 1, 0), CellValue.Number(values[index]));
        sheet.AutoFilter.Activate(new CellRange(CellAddress.First, new CellAddress(3, 0)));
        sheet.AutoFilter.Set(new ColumnFilter(0) { Average = AverageFilter.Above });

        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(workbook, xlsx);
        using (var document = SpreadsheetDocument.Open(xlsx, false))
        {
            var dynamic = document.WorkbookPart!.WorksheetParts.First().Worksheet!.Descendants<DynamicFilter>().Single();
            Assert.Equal(DynamicFilterValues.AboveAverage, dynamic.Type!.Value);
            Assert.Equal(3, dynamic.Val!.Value);
        }
        xlsx.Position = 0;
        var fromXlsx = new XlsxReader().Read(xlsx).Value!;
        using var ods = new MemoryStream();
        new OdsWriter().Write(fromXlsx, ods);
        ods.Position = 0;
        var crossed = new OdsReader().Read(ods).Value!.Sheets[0];

        Assert.Equal(AverageFilter.Above, Assert.Single(crossed.AutoFilter.Filters).Average);
        crossed.SetValue(new CellAddress(1, 0), CellValue.Number(30));
        Assert.Equal([2, 3], new SheetFilterService().RowsToHide(crossed, crossed.AutoFilter.Range!.Value, crossed.AutoFilter.Filters).Order());
    }
}
