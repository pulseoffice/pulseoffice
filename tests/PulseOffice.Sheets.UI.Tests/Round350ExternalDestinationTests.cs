using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round350ExternalDestinationTests
{
    [Fact]
    public void An_import_over_a_pivot_is_refused_and_one_over_filled_cells_counts_them()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        workbook.Pivots.Add(new PulseOffice.Sheets.Pivot.PivotDefinition
        {
            Id = "p1",
            Name = "Sales",
            SourceSheet = sheet.Name,
            SourceRange = new CellRange(new CellAddress(20, 0), new CellAddress(22, 1)),
            DestinationSheet = sheet.Name,
            Destination = CellAddress.First,
            OutputRange = new CellRange(CellAddress.First, new CellAddress(5, 2)),
        });
        sheet.SetValue(new CellAddress(10, 5), CellValue.Number(1));
        var destination = new ExternalDataDestination();

        Assert.Equal("externalData.refused.pivot", destination.RefusalKey(workbook, sheet, destination.Area(new CellAddress(1, 0), 3, 4), null));
        var free = destination.Area(new CellAddress(10, 4), 2, 3);
        Assert.Null(destination.RefusalKey(workbook, sheet, free, null));
        Assert.Equal(1, destination.Overwritten(sheet, free, null));
        Assert.Equal(0, destination.Overwritten(sheet, free, free));
    }
}
