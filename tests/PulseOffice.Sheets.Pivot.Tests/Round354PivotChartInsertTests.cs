using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round354PivotChartInsertTests
{
    [Fact]
    public void A_chart_linked_on_insertion_leaves_out_the_grand_total()
    {
        var coordinator = new PivotCoordinator(
            new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser())), new PivotRenderer());
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] regions = ["Region", "East", "West"];
        for (var row = 0; row < regions.Length; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Text(regions[row]));
            sheet.SetValue(new CellAddress(row, 1), row == 0 ? CellValue.Text("Q1") : CellValue.Number(row));
        }
        var definition = new PivotDefinition
        {
            Id = "p1", Name = "Pivot1", SourceSheet = sheet.Name,
            SourceRange = new CellRange(new CellAddress(0, 0), new CellAddress(2, 1)),
            DestinationSheet = "Pivot", Destination = CellAddress.First,
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Q1", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        };
        var written = coordinator.Apply(workbook, definition, new PivotLabels("Total", "Total {0}"));
        Assert.True(written.Succeeded);
        var stored = Assert.Single(workbook.Pivots);

        var chart = coordinator.LinkChart(workbook, stored, new ChartDefinition
        {
            Id = "c", Type = ChartType.Column, SourceSheet = "Pivot", SourceRange = written.Value.ToString(),
            PivotSource = new ChartPivotSource("Pivot1"),
        });

        Assert.Single(chart.SeriesSources!);
        Assert.True(CellRange.TryParseA1(chart.SourceRange, out var span));
        Assert.True(span.End.Row < written.Value.End.Row);
    }
}
