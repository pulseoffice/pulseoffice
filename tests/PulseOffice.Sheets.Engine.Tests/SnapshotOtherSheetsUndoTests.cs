using PulseOffice.Charts;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class SnapshotOtherSheetsUndoTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Restoring_a_sheet_snapshot_brings_back_chart_references_on_another_sheet()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var other = workbook.AddSheet("Other");
        var chart = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = workbook.Sheets[0].Name, SourceRange = "A1:B3" };
        var placed = new PlacedObject { Id = "c", Anchor = CellAddress.First, Content = chart };
        other.Objects.Add(placed);
        var snapshots = new SheetSnapshots();
        var before = snapshots.Capture(workbook.Sheets[0]);

        new SheetStructure().InsertRows(engine, 0, 0, 2);
        Assert.NotEqual(chart, other.Objects[0].Content);

        snapshots.Restore(engine, 0, before);

        Assert.Equal(chart, Assert.Single(other.Objects).Content);
    }
}
