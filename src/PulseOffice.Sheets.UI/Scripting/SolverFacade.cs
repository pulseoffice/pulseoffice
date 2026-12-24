using System.Globalization;
using System.Text.Json;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class SolverFacade(
    ISheetScriptDispatcher dispatcher, IActiveSheetContext context, ISheetReferenceReader reader, ISheetRangeReferences references,
    ISolverRequests requests, ISolverSandbox sandbox, IScriptSheetEdits edits, ISheetEditGuard guard, IScriptExecutionPermissions run) : ScriptFacade(dispatcher)
{
    private readonly Dictionary<string, ConstraintOperator> _relations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["<="] = ConstraintOperator.LessOrEqual, ["="] = ConstraintOperator.Equal, [">="] = ConstraintOperator.GreaterOrEqual,
        ["integer"] = ConstraintOperator.Integer, ["binary"] = ConstraintOperator.Binary, ["allDifferent"] = ConstraintOperator.AllDifferent,
    };

    private readonly Dictionary<string, (double Least, double Most, Func<SolverOptions, double, SolverOptions> Set)> _options = new(StringComparer.OrdinalIgnoreCase)
    {
        ["maximumSeconds"] = (1, int.MaxValue, (options, value) => options with { MaximumSeconds = (int)value }),
        ["maximumIterations"] = (1, int.MaxValue, (options, value) => options with { MaximumIterations = (int)value }),
        ["precision"] = (1e-12, 0.1, (options, value) => options with { Precision = value }),
        ["convergence"] = (0, 1, (options, value) => options with { Convergence = value }),
        ["integerTolerance"] = (0, 1, (options, value) => options with { IntegerTolerance = value }),
        ["nonNegative"] = (0, 1, (options, value) => options with { NonNegative = value != 0 }),
        ["automaticScaling"] = (0, 1, (options, value) => options with { AutomaticScaling = value != 0 }),
        ["centralDerivatives"] = (0, 1, (options, value) => options with { CentralDerivatives = value != 0 }),
        ["multiStart"] = (0, 1, (options, value) => options with { MultiStart = value != 0 }),
        ["populationSize"] = (5, 1000, (options, value) => options with { PopulationSize = (int)value }),
        ["mutationRate"] = (0, 1, (options, value) => options with { MutationRate = value }),
        ["randomSeed"] = (0, int.MaxValue, (options, value) => options with { RandomSeed = (int)value }),
        ["stallSeconds"] = (1, int.MaxValue, (options, value) => options with { StallSeconds = (int)value }),
    };

    public string Model() => Read(() => JsonSerializer.Serialize(Sheet().Solver is { } model ? Described(model) : null));

    public bool SetObjective(string reference, string goal, double target = 0) => Edit(model => model with
    {
        Objective = Areas(reference, ReferenceShape.Cell)[0],
        Goal = Enum.TryParse<SolverGoal>(goal, ignoreCase: true, out var chosen) && Enum.IsDefined(chosen)
            ? chosen : throw new ArgumentException($"'{goal}' is not a goal: use Maximum, Minimum or Value.", nameof(goal)),
        TargetValue = double.IsFinite(target) ? target : throw new ArgumentException("The target is not a number.", nameof(target)),
    });

    public bool SetVariables(string references) => Edit(model => model with { Variables = Areas(references, ReferenceShape.RangeList) });

    public bool AddConstraint(string reference, string relation, string value = "") => Edit(model =>
    {
        if (!_relations.TryGetValue(relation ?? string.Empty, out var op))
            throw new ArgumentException($"'{relation}' is not a relation: use {string.Join(", ", _relations.Keys)}.", nameof(relation));
        var constraint = new SolverModelConstraint(Areas(reference, ReferenceShape.Range)[0], op);
        if (constraint.ComparesValues)
            constraint = constraint with
            {
                Right = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    ? SolverOperand.Of(number)
                    : SolverOperand.Of(Areas(value, ReferenceShape.Range)[0]),
            };
        return model with { Constraints = [.. model.Constraints, constraint] };
    });

    public int ClearConstraints() => Write(() =>
    {
        var count = Sheet().Solver?.Constraints.Count ?? 0;
        if (count > 0) Store(Sheet().Solver! with { Constraints = [] });
        return count;
    });

    public bool SetMethod(string method) => Edit(model => model with
    {
        Method = Enum.TryParse<SolverMethod>(method, ignoreCase: true, out var chosen) && Enum.IsDefined(chosen)
            ? chosen : throw new ArgumentException($"'{method}' is not a method: use Nonlinear, Linear or Evolutionary.", nameof(method)),
    });

    public bool SetOption(string name, double value) => Edit(model =>
    {
        if (!_options.TryGetValue(name ?? string.Empty, out var option))
            throw new ArgumentException($"'{name}' is not an option: use {string.Join(", ", _options.Keys)}.", nameof(name));
        if (!(value >= option.Least && value <= option.Most))
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The option {name} goes from {option.Least} to {option.Most}."), nameof(value));
        return model with { Options = option.Set(model.Options, value) };
    });

    public string Solve()
    {
        var (trial, request) = Read(() =>
        {
            var reading = requests.Read(context.Workbook!, context.SheetIndex, Sheet().Solver ?? throw new InvalidOperationException("The sheet has no solver model."));
            if (reading.Request is not { } ready)
                throw new InvalidOperationException(reading.Constraint < 0
                    ? $"The solver model is not complete: {reading.Fault}."
                    : $"The solver constraint {reading.Constraint + 1} is not valid: {reading.Fault}.");
            Demand(ready.Variables);
            return (sandbox.Open(context.Engine!), ready);
        });

        var outcome = trial.Solve(request, null, run.Cancellation);
        run.Cancellation.ThrowIfCancellationRequested();
        if (outcome.Feasible)
            Write(() => edits.Record("Solver", () =>
            {
                Demand(request.Variables);
                context.Engine!.Batch(() =>
                {
                    for (var index = 0; index < request.Variables.Count; index++)
                        context.Engine!.SetValue(request.Variables[index], CellValue.Number(outcome.Variables[index]));
                });
                context.RequestRefresh();
                return true;
            }, done => done));

        return Read(() => JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["status"] = outcome.Status.ToString(),
            ["solved"] = outcome.Feasible,
            ["objective"] = Finite(outcome.Objective),
            ["variables"] = request.Variables.Zip(outcome.Variables, (cell, value) => new { cell = At(cell), value }).ToList(),
            ["iterations"] = outcome.Iterations,
            ["cell"] = outcome.Culprit is { } culprit ? At(culprit) : null,
        }));
    }

    public bool Clear() => Write(() =>
    {
        if (Sheet().Solver is null) return false;
        Store(null);
        return true;
    });

    private void Demand(IReadOnlyList<SheetCell> cells)
    {
        foreach (var cell in cells)
            if (!guard.CanWrite(context.Workbook!, context.Workbook!.Sheets[cell.SheetIndex], CellRange.Single(cell.Address)))
                throw new InvalidOperationException($"The cell {At(cell)} is protected: unprotect the sheet first.");
    }

    private bool Edit(Func<SolverModel, SolverModel> change) => Write(() =>
    {
        var current = Sheet().Solver ?? new SolverModel();
        var changed = change(current);
        if (changed.SameAs(current)) return false;
        Store(changed);
        return true;
    });

    private void Store(SolverModel? model) => edits.Record("Solver", () =>
    {
        Sheet().Solver = model;
        return true;
    }, done => done);

    private Dictionary<string, object?> Described(SolverModel model) => new()
    {
        ["objective"] = model.Objective is { } objective ? Shown(objective) : null,
        ["goal"] = model.Goal.ToString(),
        ["target"] = model.TargetValue,
        ["variables"] = string.Join(';', model.Variables.Select(Shown)),
        ["constraints"] = model.Constraints.Select(constraint => new Dictionary<string, object?>
        {
            ["reference"] = Shown(constraint.Left),
            ["relation"] = _relations.First(pair => pair.Value == constraint.Operator).Key,
            ["value"] = constraint.Right is not { } right ? null
                : right.Area is { } area ? Shown(area) : right.Expression ?? right.Number?.ToString(CultureInfo.InvariantCulture),
        }).ToList(),
        ["method"] = model.Method.ToString(),
        ["options"] = model.Options,
    };

    private IReadOnlyList<SolverArea> Areas(string text, ReferenceShape shape) =>
        reader.Read(context.Workbook!, text, context.SheetIndex, shape) is { Count: > 0 } read
            ? [.. read.Select(reference => new SolverArea(reference.Range, reference.SheetIndex == context.SheetIndex ? null : context.Workbook!.Sheets[reference.SheetIndex].Name))]
            : throw new ArgumentException($"'{text}' is not a valid reference.", nameof(text));

    private string Shown(SolverArea area) => area.Sheet is { } name && context.Workbook!.FindSheet(name) is { } sheet
        ? references.Qualify(context.Workbook, context.Workbook.IndexOf(sheet), area.Range.ToString(), context.SheetIndex)
        : area.Range.ToString();

    private string At(SheetCell cell) => references.Qualify(context.Workbook!, cell.SheetIndex, cell.Address.ToA1(), context.SheetIndex);

    private double? Finite(double value) => double.IsFinite(value) ? value : null;

    private Worksheet Sheet() => context.Workbook is { } workbook ? workbook.Sheets[context.SheetIndex] : throw new InvalidOperationException("No sheet is open.");
}
