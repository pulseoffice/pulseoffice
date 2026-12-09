using PulseOffice.Charts;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class BatteryL42ChartSourceTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Fact]
    public void A_chart_on_another_sheet_follows_rows_inserted_in_its_source_sheet()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var data = workbook.Sheets[0];
        data.Name = "Chart 1 column";
        var holder = workbook.AddSheet("Grafico2");
        Assert.True(CellAddress.TryParseA1("B2", out var cell));
        data[cell] = new Cell { Value = CellValue.Number(1) };
        var chart = new ChartDefinition
        {
            Id = "g",
            Type = ChartType.Column,
            SourceSheet = data.Name,
            SourceRange = "A1:D10",
            SeriesSources = [.. new ChartSourceLayout().Expand(new ChartDefinition { Id = "g", Type = ChartType.Column, SourceSheet = data.Name, SourceRange = "A1:D10" })
                .Select((source, index) => index == 2 ? source with { Values = "Grafico2!H3:H11" } : source)],
        };
        holder.Objects.Add(new PlacedObject { Id = chart.Id, Content = chart, Anchor = CellAddress.First });

        new SheetStructure().InsertRows(engine, 0, 4, 1);

        var moved = Assert.IsType<ChartDefinition>(holder.Objects[0].Content);
        Assert.Equal("A1:D11", moved.SourceRange);
        Assert.Equal("'Chart 1 column'!B2:B11", moved.SeriesSources![0].Values);
        Assert.Equal("Grafico2!H3:H11", moved.SeriesSources![2].Values);
    }
}
