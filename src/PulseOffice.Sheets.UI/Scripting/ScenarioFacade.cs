using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class ScenarioFacade(ISheetScriptDispatcher dispatcher, IActiveSheetContext context, IScenarioManager scenarios, IScriptSheetEdits edits, IScriptReferences references, IScriptProtection protection) : ScriptFacade(dispatcher)
{
    public string[] Names => Read<string[]>(() =>
        Sheet() is { } sheet ? [.. sheet.Scenarios.Select(scenario => scenario.Name)] : []);

    public int Count => Read(() => Sheet()?.Scenarios.Count ?? 0);

    public bool Capture(string name, string reference, string comment = "") => Write(() => edits.Record("Scenario", () =>
    {
        var range = references.Range(reference);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("The scenario name is empty.", nameof(name));
        protection.Unprotected("adding scenarios");
        if (context.Engine is not { } engine || Sheet() is not { } sheet) return false;

        var captured = scenarios.Capture(
            engine, context.SheetIndex, range, name, string.IsNullOrEmpty(comment) ? null : comment);

        sheet.Scenarios.RemoveAll(scenario => scenario.Name == name);
        sheet.Scenarios.Add(captured);

        return true;
    }, done => done));

    public bool Apply(string name) => Write(() => edits.Record("Scenario", () =>
    {
        if (context.Engine is not { } engine || Sheet() is not { } sheet) return false;
        var scenario = Existing(sheet, name);
        foreach (var area in scenario.Areas) protection.Cells(area);

        scenarios.Apply(engine, context.SheetIndex, scenario);

        context.RequestRefresh();

        return true;
    }, done => done));

    public bool Remove(string name) => Write(() => edits.Record("Scenario", () =>
    {
        protection.Unprotected("removing scenarios");
        if (Sheet() is not { } sheet) return false;

        var removed = sheet.Scenarios.RemoveAll(scenario => scenario.Name == name) > 0;

        if (removed) context.RequestRefresh();

        return removed;
    }, done => done));

    public string List() => Read(() => System.Text.Json.JsonSerializer.Serialize(
        Sheet() is { } sheet
            ? sheet.Scenarios.Select(scenario => new Dictionary<string, object?>
            {
                ["name"] = scenario.Name,
                ["comment"] = scenario.Comment,
                ["range"] = scenario.AreasText,
                ["cells"] = scenario.Values.Count,
                ["formulas"] = scenario.Formulas.Count,
            }).ToList()
            : []));

    public string RangeOf(string name) => Read(() =>
        Sheet() is { } sheet ? Existing(sheet, name).AreasText : string.Empty);

    public bool Rename(string name, string newName) => Edit(name, "Scenario", (sheet, scenario) =>
    {
        var renamed = (newName ?? string.Empty).Trim();
        if (renamed.Length == 0) throw new ArgumentException("The new scenario name is empty.", nameof(newName));
        if (sheet.Scenarios.Any(other => !ReferenceEquals(other, scenario) && string.Equals(other.Name, renamed, StringComparison.CurrentCultureIgnoreCase)))
            throw new ArgumentException($"There is already a scenario named '{renamed}'.", nameof(newName));
        return scenario with { Name = renamed };
    });

    public bool SetComment(string name, string comment) => Edit(name, "Scenario", (_, scenario) =>
        scenario with { Comment = string.IsNullOrWhiteSpace(comment) ? null : comment });

    public bool SetCell(string name, string reference, string value) => Edit(name, "Scenario", (_, scenario) =>
    {
        var address = references.Address(reference);
        if (!scenario.Changes(address))
            throw new ArgumentException($"The cell {address.ToA1()} is outside the scenario's range {scenario.AreasText}.", nameof(reference));
        var values = new Dictionary<CellAddress, PulseOffice.Sheets.Values.CellValue>(scenario.Values);
        var stored = new Dictionary<CellAddress, string>(scenario.Formulas);
        values.Remove(address);
        stored.Remove(address);
        if (value is { Length: > 1 } && value[0] == '=') stored[address] = value;
        else values[address] = Parsed(value);
        return scenario with { Values = values, Formulas = stored };
    });

    public bool Update(string name) => Edit(name, "Scenario", (_, scenario) =>
        context.Engine is { } engine
            ? scenarios.Capture(engine, context.SheetIndex, scenario.Areas, scenario.Name, scenario.Comment) with
            {
                PreventChanges = scenario.PreventChanges,
                BorderColorHex = scenario.BorderColorHex,
            }
            : scenario);

    public string Cells(string name) => Read(() =>
    {
        if (Sheet() is not { } sheet) return "[]";
        var scenario = Existing(sheet, name);
        return System.Text.Json.JsonSerializer.Serialize(scenario.Addresses
            .OrderBy(address => address.Row).ThenBy(address => address.Column)
            .Select(address => new Dictionary<string, object?>
            {
                ["cell"] = address.ToA1(),
                ["value"] = scenario.CellAt(address).Value.ToString(),
                ["formula"] = scenario.CellAt(address).Formula,
            })
            .ToList());
    });

    private bool Edit(string name, string label, Func<Worksheet, Scenario, Scenario> change) => Write(() => edits.Record(label, () =>
    {
        protection.Unprotected("editing scenarios");
        if (Sheet() is not { } sheet) return false;
        var scenario = Existing(sheet, name);
        var changed = change(sheet, scenario);
        if (Same(changed, scenario)) return false;
        sheet.Scenarios[sheet.Scenarios.IndexOf(scenario)] = changed;
        context.RequestRefresh();
        return true;
    }, done => done));

    private bool Same(Scenario first, Scenario second) =>
        first with { Values = second.Values, Formulas = second.Formulas } == second
        && first.Values.Count == second.Values.Count
        && first.Values.All(pair => second.Values.TryGetValue(pair.Key, out var other) && other == pair.Value)
        && first.Formulas.Count == second.Formulas.Count
        && first.Formulas.All(pair => second.Formulas.TryGetValue(pair.Key, out var other) && other == pair.Value);

    private PulseOffice.Sheets.Values.CellValue Parsed(string? value)
    {
        if (string.IsNullOrEmpty(value)) return PulseOffice.Sheets.Values.CellValue.Empty;
        if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number))
            return PulseOffice.Sheets.Values.CellValue.Number(number);
        if (bool.TryParse(value, out var flag)) return PulseOffice.Sheets.Values.CellValue.Boolean(flag);
        return PulseOffice.Sheets.Values.CellValue.Text(value);
    }

    private Scenario Existing(Worksheet sheet, string name) => scenarios.Find(sheet, name)
        ?? throw new ArgumentException(
            $"There is no scenario '{name}' on this sheet: the scenarios are {string.Join(", ", sheet.Scenarios.Select(scenario => scenario.Name))}.", nameof(name));

    private Worksheet? Sheet() =>
        context.Workbook is { } workbook ? workbook.Sheets[context.SheetIndex] : null;
}
