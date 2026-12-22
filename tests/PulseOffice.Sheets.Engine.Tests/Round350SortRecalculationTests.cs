using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using Xunit;
using SortKey = PulseOffice.Sheets.Engine.Operations.SortKey;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round350SortRecalculationTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private const int Rows = 2000;

    [Fact]
    public void Sorting_undoing_and_redoing_recalculate_the_dependent_formulas_once_each()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var sheet = workbook.Sheets[0];
        for (var row = 0; row < Rows; row++) sheet.SetValue(new CellAddress(row, 1), CellValue.Number(row));
        engine.SetFormula(new SheetCell(0, new CellAddress(0, 4)), $"=SUM(B1:B{Rows})");
        var history = new UndoStack(application: new WorkbookUndoApplication(workbook));
        var recalculations = 0;
        engine.Recalculated += (_, _) => recalculations++;

        new SheetSorter().Sort(sheet, new CellRange(new CellAddress(0, 1), new CellAddress(Rows - 1, 1)), [new SortKey(0, Ascending: false)], history: history);
        var sorted = recalculations;
        history.Undo();
        var undone = recalculations - sorted;
        history.Redo();
        var redone = recalculations - sorted - undone;

        Assert.Equal([1, 1, 1], [sorted, undone, redone]);
        Assert.Equal(Rows - 1, sheet.GetValue(new CellAddress(0, 1)).AsNumber());
        Assert.Equal((double)Rows * (Rows - 1) / 2, engine.GetValue(new SheetCell(0, new CellAddress(0, 4))).AsNumber());
    }
}
