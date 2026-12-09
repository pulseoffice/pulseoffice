using System.Globalization;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class BatteryL32OutlineTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private Workbook List(out Recalculation.CalculationEngine engine)
    {
        var (workbook, created) = fixture.CreateWorkbook();
        engine = created;
        object[][] rows = [["Region", "Amount"], ["North", 10], ["North", 20], ["South", 5]];
        for (var row = 0; row < rows.Length; row++)
            for (var column = 0; column < 2; column++)
                workbook.Sheets[0].SetValue(new CellAddress(row, column), rows[row][column] is string text
                    ? CellValue.Text(text)
                    : CellValue.Number(Convert.ToDouble(rows[row][column], CultureInfo.InvariantCulture)));
        return workbook;
    }

    private static SubtotalRequest Request() =>
        new(new CellRange(new CellAddress(0, 0), new CellAddress(3, 1)), GroupColumn: 0, ValueColumns: [1])
        {
            Outline = true, FunctionLabel = "Total", GrandTotalLabel = "Grand total",
        };

    [Fact]
    public void Restoring_the_snapshot_after_subtotals_with_collapsed_outline_leaves_no_stale_values()
    {
        var workbook = List(out var engine);
        var sheet = workbook.Sheets[0];
        var snapshots = new SheetSnapshots();
        var before = snapshots.Capture(sheet);
        new SheetSubtotals().Apply(engine, 0, Request());
        engine.RecalculateAll();
        new SheetOutline().ShowLevel(sheet, StructureAxis.Rows, 1);

        snapshots.Restore(engine, 0, before);

        Assert.All(sheet.NonEmptyCells(), pair => Assert.True(pair.Key.Row <= 3, pair.Key.ToA1()));
    }

    [Fact]
    public void Restoring_the_snapshot_after_subtotals_gives_back_the_named_range()
    {
        var workbook = List(out var engine);
        var sheet = workbook.Sheets[0];
        var original = new DefinedName("Amounts", sheet.Name + ".$B$2:$B$4");
        workbook.DefineName(original);
        var snapshots = new SheetSnapshots();
        var before = snapshots.Capture(sheet);
        new SheetSubtotals().Apply(engine, 0, Request());
        Assert.NotEqual(original, workbook.FindName("Amounts"));

        snapshots.Restore(engine, 0, before);

        Assert.Equal(original, workbook.FindName("Amounts"));
    }

    [Fact]
    public void Showing_level_two_after_level_one_keeps_the_deeper_groups_collapsed()
    {
        var sheet = new Worksheet("Sheet1");
        var outline = new SheetOutline();
        outline.Group(sheet, StructureAxis.Rows, 1, 10);
        outline.Group(sheet, StructureAxis.Rows, 2, 4);
        outline.Group(sheet, StructureAxis.Rows, 3, 3);

        outline.ShowLevel(sheet, StructureAxis.Rows, 0);
        outline.ShowLevel(sheet, StructureAxis.Rows, 1);

        Assert.False(sheet.Layout.IsRowHidden(5));
        Assert.True(sheet.Layout.IsRowHidden(2));
        Assert.True(sheet.Layout.IsRowHidden(3));
    }
}
