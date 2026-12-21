using PulseOffice.Sheets.Engine.Operations.Solving;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record SolverConstraint(SheetCell Cell, ConstraintOperator Operator, double Value = 0)
{
    public SheetCell? Reference { get; init; }

    public string? Expression { get; init; }

    public int Source { get; init; }

    public bool ComparesValues => Operator is ConstraintOperator.LessOrEqual or ConstraintOperator.Equal or ConstraintOperator.GreaterOrEqual;
}

public sealed record SolverRequest
{
    public required SheetCell? Objective { get; init; }

    public required IReadOnlyList<SheetCell> Variables { get; init; }

    public SolverGoal Goal { get; init; } = SolverGoal.Maximum;

    public double TargetValue { get; init; }

    public IReadOnlyList<SolverConstraint> Constraints { get; init; } = [];

    public SolverMethod Method { get; init; } = SolverMethod.Nonlinear;

    public SolverOptions Options { get; init; } = SolverOptions.Default;

    public bool HasIntegers => Constraints.Any(constraint => !constraint.ComparesValues);
}

public enum SolverStatus
{
    Optimal, Converged, Infeasible, Unbounded, TimeLimit, IterationLimit, Stopped, NotLinear, ErrorValue, NoVariables,
}

public sealed record SolverVariableSensitivity(double ReducedCost, double ObjectiveCoefficient, double AllowableIncrease, double AllowableDecrease);

public sealed record SolverConstraintSensitivity(int Constraint, double ShadowPrice, double AllowableIncrease, double AllowableDecrease);

public sealed record SolverSensitivity(
    bool Linear, IReadOnlyList<SolverVariableSensitivity> Variables, IReadOnlyList<SolverConstraintSensitivity> Constraints);

public sealed record SolverConstraintValue(double Left, double Right);

public sealed record SolverOutcome
{
    public required SolverStatus Status { get; init; }

    public bool Feasible { get; init; }

    public double Objective { get; init; } = double.NaN;

    public double OriginalObjective { get; init; } = double.NaN;

    public IReadOnlyList<double> Variables { get; init; } = [];

    public IReadOnlyList<double> OriginalVariables { get; init; } = [];

    public IReadOnlyList<SolverConstraintValue> ConstraintValues { get; init; } = [];

    public int Iterations { get; init; }

    public TimeSpan Elapsed { get; init; }

    public SheetCell? Culprit { get; init; }

    public SolverSensitivity? Sensitivity { get; init; }

    public bool Succeeded => Feasible && Status is SolverStatus.Optimal or SolverStatus.Converged;
}

public sealed record SolverProgress(int Iteration, double? Best, TimeSpan Elapsed);

public interface ISolver
{
    SolverOutcome Solve(CalculationEngine engine, SolverRequest request, IProgress<SolverProgress>? progress = null, CancellationToken ct = default);
}

public sealed class Solver(IEnumerable<ISolverEngine> engines, TimeProvider? clock = null) : ISolver
{
    private readonly IReadOnlyDictionary<SolverMethod, ISolverEngine> _engines = engines.ToDictionary(engine => engine.Method);
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public SolverOutcome Solve(CalculationEngine engine, SolverRequest request, IProgress<SolverProgress>? progress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(request);

        if (request.Variables.Count == 0) return new SolverOutcome { Status = SolverStatus.NoVariables };

        var originals = request.Variables
            .Select(cell => engine.Workbook.Sheets[cell.SheetIndex][cell.Address])
            .ToList();

        try
        {
            return Search(new SolverProblem(engine, request), new SolverRun(request.Options, _clock, progress, ct), request);
        }
        finally
        {
            engine.Batch(() =>
            {
                for (var index = 0; index < request.Variables.Count; index++)
                    Restore(engine, request.Variables[index], originals[index]);
            });
        }
    }

    private SolverOutcome Search(SolverProblem problem, SolverRun run, SolverRequest request)
    {
        problem.Attach(run);
        var original = problem.RawObjective(problem.Start);
        var solution = problem.HasCrossedBounds
            ? new SolverSolution(SolverStatus.Infeasible)
            : _engines[request.Method].Solve(problem, run);
        var (point, kept) = Chosen(problem, run, solution);

        var outcome = new SolverOutcome
        {
            Status = point is null && solution.Status is SolverStatus.Optimal or SolverStatus.Converged ? SolverStatus.Infeasible : solution.Status,
            Feasible = point is not null,
            OriginalObjective = original,
            OriginalVariables = [.. problem.Start],
            Iterations = run.Iterations,
            Elapsed = run.Elapsed,
            Culprit = solution.Culprit,
        };
        if (point is null) return outcome;

        return outcome with
        {
            Objective = problem.RawObjective(point),
            Variables = point,
            ConstraintValues = problem.Measure(point),
            Sensitivity = kept && !request.HasIntegers ? solution.Sensitivity : null,
        };
    }

    private (double[]? Point, bool Kept) Chosen(SolverProblem problem, SolverRun run, SolverSolution solution)
    {
        if (solution.Point is not { } proposed) return (run.Best?.Point, false);
        var evaluated = problem.Evaluate(proposed);
        if (!problem.IsFeasible(evaluated)) return (run.Best?.Point, false);
        return run.Best is { } best && best.Cost < evaluated.Cost - 1e-4 * (1 + Math.Abs(evaluated.Cost))
            ? (best.Point, false)
            : (proposed, true);
    }

    private void Restore(CalculationEngine engine, SheetCell cell, Cell original)
    {
        if (original.HasFormula) engine.SetFormula(cell, original.Formula!);
        else engine.SetValue(cell, original.Value);
    }
}
