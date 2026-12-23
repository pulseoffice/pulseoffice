using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public interface IScenarioManager
{
    Scenario Capture(CalculationEngine engine, int sheetIndex, CellRange range, string name, string? comment = null);

    Scenario Capture(CalculationEngine engine, int sheetIndex, IReadOnlyList<CellRange> areas, string name, string? comment = null);

    IReadOnlyDictionary<CellAddress, ScenarioCell> Apply(CalculationEngine engine, int sheetIndex, Scenario scenario);

    void Restore(CalculationEngine engine, int sheetIndex, IReadOnlyDictionary<CellAddress, ScenarioCell> cells);

    Scenario? Find(Worksheet sheet, string name);
}

public sealed class ScenarioManager : IScenarioManager
{
    public Scenario Capture(
        CalculationEngine engine, int sheetIndex, CellRange range, string name, string? comment = null) =>
        Capture(engine, sheetIndex, [range], name, comment);

    public Scenario Capture(
        CalculationEngine engine, int sheetIndex, IReadOnlyList<CellRange> areas, string name, string? comment = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count == 0) throw new ArgumentException("A scenario needs at least one area.", nameof(areas));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var sheet = engine.Workbook.Sheets[sheetIndex];
        var values = new Dictionary<CellAddress, CellValue>();
        var formulas = new Dictionary<CellAddress, string>();

        foreach (var address in areas.SelectMany(area => Occupied(sheet, area)?.Cells() ?? []))
        {
            var cell = sheet[address];
            values[address] = cell.Value;
            if (cell.HasFormula) formulas[address] = cell.Formula!;
        }

        return new Scenario
        {
            Name = name,
            Comment = comment,
            Range = CellRange.Enclosing(areas),
            Areas = areas,
            Values = values,
            Formulas = formulas,
        };
    }

    private CellRange? Occupied(Worksheet sheet, CellRange range)
    {
        var bottom = Math.Min(range.End.Row, sheet.LastUsedRow);
        var right = Math.Min(range.End.Column, sheet.LastUsedColumn);
        return bottom < range.Start.Row || right < range.Start.Column ? null : new CellRange(range.Start, new CellAddress(bottom, right));
    }

    public IReadOnlyDictionary<CellAddress, ScenarioCell> Apply(
        CalculationEngine engine, int sheetIndex, Scenario scenario)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(scenario);

        var sheet = engine.Workbook.Sheets[sheetIndex];
        var previous = new Dictionary<CellAddress, ScenarioCell>();
        var target = new Dictionary<CellAddress, ScenarioCell>();

        var addresses = scenario.Addresses.ToHashSet();
        foreach (var area in scenario.Areas) addresses.UnionWith(Occupied(sheet, area)?.Cells() ?? []);

        foreach (var address in addresses)
        {
            var cell = sheet[address];
            previous[address] = new ScenarioCell(cell.Value, cell.HasFormula ? cell.Formula : null);
            target[address] = scenario.CellAt(address);
        }

        Restore(engine, sheetIndex, target);
        return previous;
    }

    public void Restore(CalculationEngine engine, int sheetIndex, IReadOnlyDictionary<CellAddress, ScenarioCell> cells)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(cells);

        foreach (var (address, cell) in cells)
        {
            var target = new SheetCell(sheetIndex, address);
            if (cell.HasFormula) engine.SetFormula(target, cell.Formula!);
            else engine.SetValue(target, cell.Value);
        }
    }

    public Scenario? Find(Worksheet sheet, string name)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        return sheet.Scenarios.FirstOrDefault(
            scenario => string.Equals(scenario.Name, name, StringComparison.CurrentCultureIgnoreCase));
    }
}
