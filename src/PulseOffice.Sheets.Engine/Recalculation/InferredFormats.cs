using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Formats;
using PulseOffice.Sheets.Engine.Parsing;

namespace PulseOffice.Sheets.Engine.Recalculation;

internal sealed class InferredFormats(
    CalculationEngine engine, IReadOnlyDictionary<SheetCell, FormulaNode> formulas, DependencyGraph graph,
    Func<SheetCell, IFormatLookup> lookups, IFormulaFormatInference inference)
{
    private readonly HashSet<SheetCell> _restyled = [];

    public int Of(SheetCell cell) =>
        engine.Workbook.Calculation.InfersFormulaFormats && formulas.TryGetValue(cell, out var formula)
            ? inference.Infer(formula, lookups(cell))
            : 0;

    public void Infer(IEnumerable<SheetCell> cells)
    {
        if (!engine.Workbook.Calculation.InfersFormulaFormats) return;
        var (order, circular) = graph.TopologicalOrder(cells.Where(formulas.ContainsKey).ToHashSet());
        foreach (var cell in order.Concat(circular))
        {
            if (engine.SheetAt(cell.SheetIndex) is not { } sheet) continue;
            var inferred = Of(cell);
            if (sheet[cell.Address].InferredFormatId != inferred) sheet[cell.Address] = sheet[cell.Address] with { InferredFormatId = inferred };
        }
    }

    public bool Note(Worksheet sheet, CellAddress address, int previousStyle)
    {
        var workbook = engine.Workbook;
        if (formulas.Count == 0 || !workbook.Calculation.InfersFormulaFormats) return false;
        if (workbook.Styles.Get(previousStyle).NumberFormatId == workbook.Styles.Get(sheet.StyleIdAt(address)).NumberFormatId) return false;
        var index = workbook.IndexOf(sheet);
        return index >= 0 && _restyled.Add(new SheetCell(index, address));
    }

    public void Follow()
    {
        if (_restyled.Count == 0) return;
        List<SheetCell> restyled = [.. _restyled];
        _restyled.Clear();
        Infer(graph.TransitiveDependents(restyled).ToList());
    }
}
