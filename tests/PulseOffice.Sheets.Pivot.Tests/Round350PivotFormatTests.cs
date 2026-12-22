using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round350PivotFormatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_value_field_takes_the_source_format_only_when_every_number_shares_it(bool uniform)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Q"));
        var percent = workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = 10 });
        for (var row = 1; row <= 2; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Text(row == 1 ? "North" : "South"));
            sheet.SetValue(new CellAddress(row, 1), CellValue.Number(row * 10));
            if (uniform || row == 1) sheet.SetStyle(new CellAddress(row, 1), percent);
        }
        var definition = new PivotDefinition
        {
            Id = "p1",
            Name = "Summary",
            SourceSheet = sheet.Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(2, 1)),
            DestinationSheet = "Pivot",
            Destination = CellAddress.First,
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Q", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        };

        new PivotCoordinator(new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser())), new PivotRenderer())
            .Apply(workbook, definition, new PivotLabels("Total", "Total {0}"));

        var pivot = workbook.FindSheet("Pivot")!;
        var values = pivot.NonEmptyCells().Where(pair => pair.Value.Value.Kind == ValueKind.Number).Select(pair => workbook.Styles.Get(pivot.StyleIdAt(pair.Key)).NumberFormatId).ToList();
        Assert.NotEmpty(values);
        Assert.All(values, id => Assert.Equal(uniform ? 10 : 0, id));
    }
}
