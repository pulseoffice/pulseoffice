using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round415ChartLabelReferenceTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Labels_taken_from_cells_follow_rows_and_sheet_names()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var data = workbook.Sheets[0];
        var other = workbook.AddSheet("Labels");
        var chart = new ChartDefinition { Id = "g", Type = ChartType.Column, SourceSheet = data.Name, SourceRange = "A1:A2" }
            .WithSeriesFormat(0, new ChartSeriesFormat { LabelCells = new ChartLabelCells("Labels!B2:B3", ["a", "b"]) });
        data.Objects.Add(new PlacedObject { Id = chart.Id, Content = chart, Anchor = new CellAddress(1, 3) });
        string? Reference() => ((ChartDefinition)data.Objects[0].Content).SeriesFormat(0).LabelCells!.Reference;

        new SheetStructure().InsertRows(engine, 1, 0, 2);
        Assert.Equal("Labels!B4:B5", Reference());

        var renaming = new SheetRenaming();
        renaming.Apply(engine, renaming.Plan(workbook, other, "Names"));
        Assert.Equal("Names!B4:B5", Reference());

        new SheetStructure().DeleteRows(engine, 1, 0, 8);
        Assert.Equal(ChartSourceReferences.Broken, Reference());
    }
}
