using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round346ChartCategoryTests
{
    [Fact]
    public void Points_past_the_categories_are_numbered()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        for (var row = 0; row < 5; row++)
        {
            if (row < 3) sheet.SetValue(new CellAddress(row, 0), CellValue.Text("C" + row));
            sheet.SetValue(new CellAddress(row, 1), CellValue.Number(row));
        }
        var chart = new ChartDefinition
        {
            Id = "c",
            Type = ChartType.Column,
            SourceSheet = sheet.Name,
            SourceRange = "A1:B3",
            SeriesSources = [new ChartSeriesSource(null, $"{sheet.Name}!B1:B5", $"{sheet.Name}!A1:A3")],
        };

        var data = new ChartDataExtractor().Extract(workbook, chart);

        Assert.Equal(["C0", "C1", "C2", "4", "5"], data.Categories);
    }
}
