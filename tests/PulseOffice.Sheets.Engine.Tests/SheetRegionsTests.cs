using System.Diagnostics;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class SheetRegionsTests
{
    [Fact]
    public void LaRegioneDiUnaColonnaLungaSiTrovaInTempoLineare()
    {
        CellRange region = default;
        new PulseOffice.Testing.GrowthCheck().Linear(rows =>
        {
            var sheet = new Worksheet("Dati");
            for (var row = 0; row < rows; row++) sheet.SetValue(new CellAddress(row, 1), CellValue.Number(row));
            return () => region = new SheetRegions().CurrentRegion(sheet, new CellAddress(rows / 2, 1));
        }, 40_000);

        Assert.Equal(new CellRange(new CellAddress(0, 1), new CellAddress(39_999, 1)), region);
    }

    [Fact]
    public void LaRegioneCresceAncheInDiagonale()
    {
        var sheet = new Worksheet("Dati");
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(1));
        sheet.SetValue(new CellAddress(2, 2), CellValue.Number(2));
        sheet.SetValue(new CellAddress(3, 3), CellValue.Number(3));

        var region = new SheetRegions().CurrentRegion(sheet, new CellAddress(1, 1));

        Assert.Equal(new CellRange(new CellAddress(1, 1), new CellAddress(3, 3)), region);
    }

    [Fact]
    public void An_empty_cell_inside_or_next_to_data_grows_to_the_region()
    {
        var sheet = new Worksheet("Data");
        sheet.SetValue(new CellAddress(0, 0), CellValue.Number(1));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(2));
        sheet.SetValue(new CellAddress(3, 1), CellValue.Number(3));
        var regions = new SheetRegions();

        Assert.Equal(new CellRange(new CellAddress(0, 0), new CellAddress(3, 1)), regions.CurrentRegion(sheet, new CellAddress(2, 1)));
        Assert.Equal(new CellRange(new CellAddress(0, 0), new CellAddress(3, 2)), regions.CurrentRegion(sheet, new CellAddress(2, 2)));
        Assert.Equal(CellRange.Single(new CellAddress(10, 10)), regions.CurrentRegion(sheet, new CellAddress(10, 10)));
    }
}
