using System.Globalization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round370PivotTests
{
    private static readonly IPivotEngine Engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(),
        new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    private static Workbook Data()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Date"));
        sheet.SetValue(new CellAddress(0, 2), CellValue.Text("Qty"));
        var date = workbook.NumberFormats.Register("dd/mm/yyyy");
        for (var row = 1; row <= 2; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Text(row == 1 ? "North" : "South"));
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(46000 + row), Formula = "=DATE(2025;12;31)+" + row, InferredFormatId = date };
            sheet.SetValue(new CellAddress(row, 2), CellValue.Number(row * 10));
        }
        return workbook;
    }

    [Fact]
    public void A_column_of_date_formulas_is_a_date_column()
    {
        var workbook = Data();
        var source = new RangePivotSource(workbook.Sheets[0], new CellRange(CellAddress.First, new CellAddress(2, 2)));

        Assert.True(source.IsDateColumn(1));
        Assert.False(source.IsDateColumn(2));
    }

    [Fact]
    public void Rendering_records_the_shown_value_captions_for_the_writers()
    {
        var workbook = Data();
        var labels = new PivotLabels("Gesamt", "{0} Ergebnis", "(leer)")
        {
            Culture = CultureInfo.InvariantCulture,
            Values = "Werte",
            ValueCaptionFormat = "{0} von {1}",
            AggregationNames = new Dictionary<PivotAggregation, string> { [PivotAggregation.Sum] = "Summe" },
        };
        var pivot = new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = workbook.Sheets[0].Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(2, 2)),
            DestinationSheet = "Out", Destination = CellAddress.First,
            Fields = [new() { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row }, new() { SourceName = "Qty", SourceColumnIndex = 2, Area = PivotArea.Value }],
        };

        Assert.True(new PivotCoordinator(Engine, new PivotRenderer()).Apply(workbook, pivot, labels).Succeeded);

        var stored = workbook.Pivots.Single();
        Assert.Equal(["Summe von Qty"], stored.ShownValueCaptions);
        Assert.Equal("Werte", stored.ShownValuesCaption);
    }
}
