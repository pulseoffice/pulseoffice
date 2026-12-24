using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round399OdsPivotTableSourceTests
{
    [Fact]
    public void The_source_table_of_a_pivot_crosses_ods()
    {
        var workbook = Round399OdsPivotDataLayoutTests.TwoValues(PivotValuesAxis.Column, null);
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "Sales", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(1, 2)) });
        workbook.Pivots[0] = workbook.Pivots[0] with { SourceTable = "Sales" };
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;

        Assert.Equal("Sales", Assert.Single(new OdsReader().Read(stream).Value!.Pivots).SourceTable);
    }
}
