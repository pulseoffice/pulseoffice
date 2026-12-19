using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class GuiBatteryArrayRowTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private readonly SheetStructure _structure = new();

    private static CellAddress A(int row, int column) => new(row, column);

    private (Workbook Workbook, CalculationEngine Engine) Sample()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        for (var row = 1; row <= 12; row++) engine.SetValue(new SheetCell(0, A(row, 1)), CellValue.Number(row * 10));
        workbook.DefineName(new DefinedName("Amounts", $"{workbook.Sheets[0].Name}.$B$2:$B$13"));
        engine.SetArrayFormula(new SheetCell(0, A(1, 2)), new CellRange(A(1, 2), A(3, 2)), "=B2:B4*2");
        engine.SetFormula(new SheetCell(0, A(13, 1)), "=SUM(Amounts)");
        engine.RecalculateAll();
        return (workbook, engine);
    }

    [Fact]
    public void Clearing_a_legacy_array_drops_its_area_and_setting_it_again_restores_it()
    {
        var (workbook, engine) = Sample();
        var anchor = new SheetCell(0, A(1, 2));

        engine.ClearArrayFormula(anchor);

        Assert.All(new CellRange(A(1, 2), A(3, 2)).Cells(), address => Assert.False(workbook.Sheets[0][address].IsPartOfArrayFormula));
        Assert.True(workbook.Sheets[0][A(2, 2)].Value.IsEmpty);
        Assert.False(_structure.BreaksArrays(workbook, 0, StructureAxis.Rows, 3, 1, insertion: true));

        engine.SetArrayFormula(anchor, new CellRange(A(1, 2), A(3, 2)), "=B2:B4*2");
        Assert.Equal(CellValue.Number(60), workbook.Sheets[0][A(3, 2)].Value);
    }

    [Fact]
    public void Whole_rows_inside_an_array_area_break_it_and_rows_outside_do_not()
    {
        var (workbook, _) = Sample();

        Assert.True(_structure.BreaksArrays(workbook, 0, StructureAxis.Rows, 3, 1, insertion: true));
        Assert.True(_structure.BreaksArrays(workbook, 0, StructureAxis.Rows, 2, 1, insertion: false));
        Assert.False(_structure.BreaksArrays(workbook, 0, StructureAxis.Rows, 1, 1, insertion: true));
        Assert.False(_structure.BreaksArrays(workbook, 0, StructureAxis.Rows, 1, 3, insertion: false));
        Assert.False(_structure.BreaksArrays(workbook, 0, StructureAxis.Columns, 2, 1, insertion: true));
    }

    [Fact]
    public void Undoing_a_row_insertion_leaves_no_stray_value_below_the_moved_sum()
    {
        var (workbook, engine) = Sample();
        var checkpoints = new WorkbookCheckpoints(new SheetSnapshots());
        var before = checkpoints.Capture(workbook);

        _structure.InsertRows(engine, 0, 5, 1);
        checkpoints.Restore(engine, workbook, before);

        Assert.Equal("=SUM(Amounts)", workbook.Sheets[0][A(13, 1)].Formula);
        Assert.True(workbook.Sheets[0][A(14, 1)].Value.IsEmpty);
    }
}
