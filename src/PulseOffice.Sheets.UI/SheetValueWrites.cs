using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI;

public interface ISheetValueWrites
{
    void Write(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, CellValue Value)> values,
        string description);

    void Write(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, CellValue Value)> values,
        IReadOnlyList<(CellAddress Address, string Formula)> formulas,
        string description);

    void WriteCells(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, Cell Cell)> cells,
        string description);
}

public sealed class SheetValueWrites(ISheetSnapshots snapshots) : ISheetValueWrites
{
    public void Write(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, CellValue Value)> values,
        string description) => Write(context, engine, values, [], description);

    public void WriteCells(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, Cell Cell)> cells,
        string description)
    {
        ArgumentNullException.ThrowIfNull(cells);
        Write(context, engine,
            [.. cells.Where(entry => !entry.Cell.HasFormula).Select(entry => (entry.Address, entry.Cell.Value))],
            [.. cells.Where(entry => entry.Cell.HasFormula).Select(entry => (entry.Address, entry.Cell.Formula!))],
            [.. cells.Select(entry => (entry.Address, entry.Cell.ExplicitStyle ? entry.Cell.StyleId : (int?)null))],
            description);
    }

    public void Write(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, CellValue Value)> values,
        IReadOnlyList<(CellAddress Address, string Formula)> formulas,
        string description) => Write(context, engine, values, formulas, [], description);

    private void Write(
        IActiveSheetContext context,
        CalculationEngine engine,
        IReadOnlyList<(CellAddress Address, CellValue Value)> values,
        IReadOnlyList<(CellAddress Address, string Formula)> formulas,
        IReadOnlyList<(CellAddress Address, int? StyleId)> styles,
        string description)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(formulas);

        if (context.Workbook is not { } workbook || values.Count + formulas.Count == 0) return;

        var sheetIndex = context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        var before = snapshots.Capture(sheet);

        engine.Batch(() =>
        {
            foreach (var (address, value) in values)
                engine.SetValue(new SheetCell(sheetIndex, address), value);
            foreach (var (address, formula) in formulas)
                engine.SetFormula(new SheetCell(sheetIndex, address), formula);
        });
        foreach (var (address, styleId) in styles)
            sheet.SetOwnStyle(address, styleId);

        var after = snapshots.Capture(sheet);

        context.History?.Push(new DelegateAction(
            description,
            redo: () => snapshots.Restore(engine, sheetIndex, after),
            undo: () => snapshots.Restore(engine, sheetIndex, before)));

        context.RequestRefresh();
    }
}
