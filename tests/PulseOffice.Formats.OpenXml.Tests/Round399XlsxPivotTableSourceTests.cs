using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round399XlsxPivotTableSourceTests
{
    [Fact]
    public void A_pivot_over_a_table_is_written_with_the_table_name_and_keeps_it()
    {
        var workbook = Round264XlsxPivotTests.Pivoted(new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value });
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "Sales", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(1, 2)) });
        workbook.Pivots[0] = workbook.Pivots[0] with { SourceTable = "Sales" };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using (var document = SpreadsheetDocument.Open(new MemoryStream(stream.ToArray()), false))
        {
            var source = document.WorkbookPart!.PivotTableCacheDefinitionParts.Single().PivotCacheDefinition!.CacheSource!.WorksheetSource!;
            Assert.Equal("Sales", source.Name?.Value);
            Assert.Null(source.Reference);
        }

        var read = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots);
        Assert.Equal("Sales", read.SourceTable);
        Assert.Equal(new CellRange(CellAddress.First, new CellAddress(1, 2)), read.SourceRange);
    }
}
