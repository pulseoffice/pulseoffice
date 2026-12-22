using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round342PivotBoldTests
{
    [Fact]
    public void Inner_item_values_are_regular_and_the_grand_total_is_bold()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Qty"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(3));
        var coordinator = new PivotCoordinator(new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser())), new PivotRenderer());

        coordinator.Apply(workbook, new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name,
            SourceRange = new CellRange(new CellAddress(0, 0), new CellAddress(1, 1)),
            DestinationSheet = "Pivot", Destination = CellAddress.First,
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Qty", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        }, new PivotLabels("Grand Total", "{0} Total"));

        var pivot = workbook.FindSheet("Pivot")!;
        bool Bold(int row) => workbook.Styles.Get(pivot.StyleIdAt(new CellAddress(row, 1))).Font.Bold;

        Assert.False(Bold(1));
        Assert.True(Bold(2));
    }
}
