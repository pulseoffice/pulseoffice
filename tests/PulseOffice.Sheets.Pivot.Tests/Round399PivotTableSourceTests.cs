using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round399PivotTableSourceTests
{
    [Fact]
    public void A_pivot_over_a_table_follows_the_table_when_it_grows()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Name"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        for (var row = 1; row <= 3; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Text("n" + row));
            sheet.SetValue(new CellAddress(row, 1), CellValue.Number(row));
        }
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "Sales", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(3, 1)) });
        var coordinator = new PivotCoordinator(new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser())), new PivotRenderer());

        var result = coordinator.Apply(workbook, new PivotDefinition
        {
            Id = "p",
            Name = "P",
            SourceSheet = sheet.Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(2, 1)),
            SourceTable = "Sales",
            DestinationSheet = "Pivot",
            Destination = CellAddress.First,
            Fields = [new() { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value }],
        }, new PivotLabels("Total", "{0} total"));

        Assert.True(result.Succeeded);
        var stored = Assert.Single(workbook.Pivots);
        Assert.Equal(new CellRange(CellAddress.First, new CellAddress(3, 1)), stored.SourceRange);
        Assert.Equal("Sales", stored.SourceTable);
        Assert.Contains(workbook.FindSheet("Pivot")!.NonEmptyCells(), pair => pair.Value.Value.IsNumeric && pair.Value.Value.AsNumber() == 6);
    }
}
