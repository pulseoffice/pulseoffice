using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using Workbook = PulseOffice.Sheets.Workbook;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round399ColourSortTests
{
    private static readonly SortField[] Fields =
    [
        new SortField(0) { Mark = new SortMark(SortBasis.CellColor, "#FFC7CE") },
        new SortField(1, false) { Mark = new SortMark(SortBasis.FontColor, "#9C0006") },
        new SortField(1) { Mark = new SortMark(SortBasis.Icon, Icon: new PulseOffice.Sheets.Formatting.ConditionalIconChoice("3Arrows", 2)) },
    ];

    private static Workbook Book()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        for (var row = 0; row < 3; row++)
            for (var column = 0; column < 2; column++)
                sheet.SetValue(new CellAddress(row, column), row == 0 ? CellValue.Text("H" + column) : CellValue.Number(row));
        sheet.AutoFilter.Activate(new CellRange(CellAddress.First, new CellAddress(2, 1)));
        sheet.AutoFilter.Remember(new SortSettings { Fields = Fields });
        return workbook;
    }

    [Fact]
    public void Colour_and_icon_sort_levels_cross_both_formats()
    {
        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(Book(), xlsx);
        xlsx.Position = 0;
        using (var document = SpreadsheetDocument.Open(new MemoryStream(xlsx.ToArray()), false))
        {
            var conditions = document.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<DocumentFormat.OpenXml.Spreadsheet.SortCondition>().ToList();
            Assert.Equal(DocumentFormat.OpenXml.Spreadsheet.SortByValues.CellColor, conditions[0].SortBy?.Value);
            Assert.NotNull(conditions[0].FormatId);
            Assert.Equal(DocumentFormat.OpenXml.Spreadsheet.SortByValues.Icon, conditions[2].SortBy?.Value);
        }
        using var ods = new MemoryStream();
        new OdsWriter().Write(Book(), ods);
        ods.Position = 0;

        foreach (var read in new[] { new XlsxReader().Read(xlsx).Value!, new OdsReader().Read(ods).Value! })
            Assert.Equal(Fields.Select(field => field.Mark), read.Sheets[0].AutoFilter.Sort!.Fields.Select(field => field.Mark));
    }
}
