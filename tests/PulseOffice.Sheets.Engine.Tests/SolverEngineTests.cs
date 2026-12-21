using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Operations.Solving;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

internal static class SolverKit
{
    public static ISolver Create()
    {
        var branching = new BranchAndBound();
        return new Solver([new NonlinearEngine(branching), new LinearEngine(new LinearModelReader(), branching), new EvolutionaryEngine()]);
    }
}

public class SolverEngineTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private static readonly SolverOptions Seeded = new() { RandomSeed = 7, PopulationSize = 30 };

    private static SheetCell At(string a1) => CellAddress.TryParseA1(a1, out var address) ? new SheetCell(0, address) : throw new ArgumentException(a1);

    private static SolverConstraint Limit(string cell, ConstraintOperator op, double value = 0, int source = 0) => new(At(cell), op, value) { Source = source };

    private CalculationEngine Model(double[] variables, params (string Cell, string Formula)[] formulas)
    {
        var (_, engine) = fixture.CreateWorkbook();
        for (var row = 0; row < variables.Length; row++) engine.SetValue(new SheetCell(0, new CellAddress(row, 0)), CellValue.Number(variables[row]));
        foreach (var (cell, formula) in formulas) engine.SetFormula(At(cell), formula);
        return engine;
    }

    private static SolverRequest Request(SolverMethod method, SolverGoal goal, int variables, params SolverConstraint[] constraints) => new()
    {
        Objective = At("B1"),
        Variables = [.. Enumerable.Range(0, variables).Select(row => new SheetCell(0, new CellAddress(row, 0)))],
        Goal = goal,
        Method = method,
        Constraints = constraints,
        Options = Seeded,
    };

    [Fact]
    public void The_glass_company_problem_gives_the_published_optimum_and_sensitivity()
    {
        var engine = Model([0, 0], ("B1", "=3*A1+5*A2"), ("C1", "=1*A1+0*A2"), ("C2", "=2*A2"), ("C3", "=3*A1+2*A2"));

        var outcome = SolverKit.Create().Solve(engine, Request(SolverMethod.Linear, SolverGoal.Maximum, 2,
            Limit("C1", ConstraintOperator.LessOrEqual, 4), Limit("C2", ConstraintOperator.LessOrEqual, 12), Limit("C3", ConstraintOperator.LessOrEqual, 18)),
            ct: TestContext.Current.CancellationToken);

        Assert.Equal(SolverStatus.Optimal, outcome.Status);
        Assert.Equal(36, outcome.Objective, 8);
        Assert.Equal([2, 6], outcome.Variables.Select(value => Math.Round(value, 8)));
        Assert.Equal(0, engine.GetValue(At("A1")).AsNumber());
        var sensitivity = Assert.IsType<SolverSensitivity>(outcome.Sensitivity);
        Assert.Equal([0, 1.5, 1], sensitivity.Constraints.Select(row => Math.Round(row.ShadowPrice, 8)));
        Assert.Equal([double.PositiveInfinity, 6, 6], sensitivity.Constraints.Select(row => Math.Round(row.AllowableIncrease, 8)));
        Assert.Equal([2, 6, 6], sensitivity.Constraints.Select(row => Math.Round(row.AllowableDecrease, 8)));
        Assert.Equal([4.5, double.PositiveInfinity], sensitivity.Variables.Select(row => Math.Round(row.AllowableIncrease, 8)));
        Assert.Equal([3, 3], sensitivity.Variables.Select(row => Math.Round(row.AllowableDecrease, 8)));
        Assert.Equal([3, 5], sensitivity.Variables.Select(row => Math.Round(row.ObjectiveCoefficient, 8)));
    }

    [Fact]
    public void A_minimum_with_equal_and_at_least_rows_needs_the_first_phase()
    {
        var engine = Model([0, 0], ("B1", "=0.4*A1+0.5*A2"), ("C1", "=0.3*A1+0.1*A2"), ("C2", "=0.5*A1+0.5*A2"), ("C3", "=0.6*A1+0.4*A2"));

        var outcome = SolverKit.Create().Solve(engine, Request(SolverMethod.Linear, SolverGoal.Minimum, 2,
            Limit("C1", ConstraintOperator.LessOrEqual, 2.7), Limit("C2", ConstraintOperator.Equal, 6), Limit("C3", ConstraintOperator.GreaterOrEqual, 6)),
            ct: TestContext.Current.CancellationToken);

        Assert.Equal(5.25, outcome.Objective, 8);
        Assert.Equal([7.5, 4.5], outcome.Variables.Select(value => Math.Round(value, 8)));
        Assert.Equal([-0.5, 1.1, 0], outcome.Sensitivity!.Constraints.Select(row => Math.Round(row.ShadowPrice, 8)));
    }

    [Theory]
    [InlineData(ConstraintOperator.Integer, 20, 4, 0)]
    [InlineData(ConstraintOperator.Binary, 9, 1, 1)]
    public void Integers_and_binaries_are_branched(ConstraintOperator kind, double best, double first, double second)
    {
        var engine = Model([0, 0], ("B1", "=5*A1+4*A2"), ("C1", "=6*A1+4*A2"), ("C2", "=A1+2*A2"));

        var outcome = SolverKit.Create().Solve(engine, Request(SolverMethod.Linear, SolverGoal.Maximum, 2,
            Limit("C1", ConstraintOperator.LessOrEqual, 24), Limit("C2", ConstraintOperator.LessOrEqual, 6), Limit("A1", kind), Limit("A2", kind)),
            ct: TestContext.Current.CancellationToken);

        Assert.Equal((SolverStatus.Optimal, best), (outcome.Status, outcome.Objective));
        Assert.Equal([first, second], outcome.Variables);
        Assert.Null(outcome.Sensitivity);
    }

    [Theory]
    [InlineData(SolverMethod.Linear)]
    [InlineData(SolverMethod.Evolutionary)]
    public void All_different_cells_become_a_permutation(SolverMethod method)
    {
        var engine = Model([1, 1, 1, 1], ("B1", "=4*A1+1*A2+3*A3+2*A4"));

        var outcome = SolverKit.Create().Solve(engine, Request(method, SolverGoal.Maximum, 4,
            [.. Enumerable.Range(1, 4).Select(row => Limit($"A{row}", ConstraintOperator.AllDifferent, source: 3))]),
            ct: TestContext.Current.CancellationToken);

        Assert.Equal(30, outcome.Objective);
        Assert.Equal([4, 1, 3, 2], outcome.Variables);
    }

    [Theory]
    [InlineData(SolverMethod.Linear)]
    [InlineData(SolverMethod.Nonlinear)]
    public void Contradicting_and_open_models_are_told_apart(SolverMethod method)
    {
        var engine = Model([1, 1], ("B1", "=A1+A2"), ("C1", "=A1-A2"), ("C2", "=A1+A2"));
        var solver = SolverKit.Create();

        var contradicting = solver.Solve(engine, Request(method, SolverGoal.Maximum, 2,
            Limit("C2", ConstraintOperator.LessOrEqual, 1), Limit("C2", ConstraintOperator.GreaterOrEqual, 3)), ct: TestContext.Current.CancellationToken);
        var open = solver.Solve(engine, Request(method, SolverGoal.Maximum, 2, Limit("C1", ConstraintOperator.LessOrEqual, 1)), ct: TestContext.Current.CancellationToken);
        var crossed = solver.Solve(engine, Request(method, SolverGoal.Maximum, 2,
            Limit("A1", ConstraintOperator.LessOrEqual, 1), Limit("A1", ConstraintOperator.GreaterOrEqual, 3)), ct: TestContext.Current.CancellationToken);

        Assert.Equal((SolverStatus.Infeasible, false), (contradicting.Status, contradicting.Feasible));
        Assert.Equal(SolverStatus.Unbounded, open.Status);
        Assert.Equal(SolverStatus.Infeasible, crossed.Status);
    }

    [Fact]
    public void The_linear_engine_names_the_cell_that_is_not_linear()
    {
        var engine = Model([1, 1], ("B1", "=A1+A2"), ("C1", "=A1*A2"));

        var outcome = SolverKit.Create().Solve(engine, Request(SolverMethod.Linear, SolverGoal.Maximum, 2, Limit("C1", ConstraintOperator.LessOrEqual, 4)),
            ct: TestContext.Current.CancellationToken);

        Assert.Equal((SolverStatus.NotLinear, At("C1")), (outcome.Status, outcome.Culprit));
    }

    [Fact]
    public void The_banana_valley_is_followed_to_its_floor()
    {
        var engine = Model([-1.2, 1], ("B1", "=100*(A2-A1^2)^2+(1-A1)^2"));
        var request = Request(SolverMethod.Nonlinear, SolverGoal.Minimum, 2) with { Options = Seeded with { NonNegative = false } };

        var outcome = SolverKit.Create().Solve(engine, request, ct: TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded);
        Assert.Equal(1, outcome.Variables[0], 3);
        Assert.Equal(1, outcome.Variables[1], 3);
    }

    [Fact]
    public void Published_nonlinear_problems_with_constraints_reach_their_optimum()
    {
        var solver = SolverKit.Create();
        var quadratic = Model([0.5, 0.5, 0.5],
            ("B1", "=9-8*A1-6*A2-4*A3+2*A1^2+2*A2^2+A3^2+2*A1*A2+2*A1*A3"), ("C1", "=A1+A2+2*A3"));
        var first = solver.Solve(quadratic, Request(SolverMethod.Nonlinear, SolverGoal.Minimum, 3, Limit("C1", ConstraintOperator.LessOrEqual, 3)),
            ct: TestContext.Current.CancellationToken);
        Assert.Equal(1.0 / 9, first.Objective, 5);
        Assert.Equal(-2.0 / 9, first.Sensitivity!.Constraints[0].ShadowPrice, 3);

        var mixed = Model([1, 5, 5, 1], ("B1", "=A1*A4*(A1+A2+A3)+A3"), ("C1", "=A1*A2*A3*A4"), ("C2", "=A1^2+A2^2+A3^2+A4^2"));
        var second = solver.Solve(mixed, Request(SolverMethod.Nonlinear, SolverGoal.Minimum, 4,
            [Limit("C1", ConstraintOperator.GreaterOrEqual, 25), Limit("C2", ConstraintOperator.Equal, 40),
                .. Enumerable.Range(1, 4).SelectMany(row => new[] { Limit($"A{row}", ConstraintOperator.GreaterOrEqual, 1), Limit($"A{row}", ConstraintOperator.LessOrEqual, 5) })]),
            ct: TestContext.Current.CancellationToken);
        Assert.Equal(17.0140173, second.Objective, 3);
        Assert.Equal([1, 4.743, 3.821, 1.379], second.Variables.Select(value => Math.Round(value, 3)));
    }

    [Fact]
    public void Many_starts_leave_a_local_minimum()
    {
        var engine = Model([4], ("B1", "=(A1-4)^2*(A1-1)^2+0.5*A1"));

        var single = SolverKit.Create().Solve(engine, Request(SolverMethod.Nonlinear, SolverGoal.Minimum, 1), ct: TestContext.Current.CancellationToken);
        var request = Request(SolverMethod.Nonlinear, SolverGoal.Minimum, 1);
        var many = SolverKit.Create().Solve(engine, request with { Options = request.Options with { MultiStart = true, PopulationSize = 8 } }, ct: TestContext.Current.CancellationToken);

        Assert.InRange(single.Variables[0], 3.8, 4);
        Assert.InRange(many.Variables[0], 0.9, 1);
    }

    [Fact]
    public void The_evolutionary_engine_crosses_a_surface_full_of_minima_and_steps()
    {
        var engine = Model([3.2, -2.1], ("B1", "=20+A1^2-10*COS(2*PI()*A1)+A2^2-10*COS(2*PI()*A2)+IF(ABS(A1)>1;5;0)"));
        var outcome = SolverKit.Create().Solve(engine, Request(SolverMethod.Evolutionary, SolverGoal.Minimum, 2,
            Limit("A1", ConstraintOperator.GreaterOrEqual, -5), Limit("A1", ConstraintOperator.LessOrEqual, 5),
            Limit("A2", ConstraintOperator.GreaterOrEqual, -5), Limit("A2", ConstraintOperator.LessOrEqual, 5)), ct: TestContext.Current.CancellationToken);

        Assert.Equal(SolverStatus.Converged, outcome.Status);
        Assert.Equal(0, outcome.Objective, 5);
    }

    [Fact]
    public void A_right_side_may_be_a_cell_that_depends_on_the_variables()
    {
        var engine = Model([0, 0], ("B1", "=A1+A2"), ("C1", "=A1"), ("D1", "=10-A2*2"), ("E1", "=6"));

        var outcome = SolverKit.Create().Solve(engine, Request(SolverMethod.Linear, SolverGoal.Maximum, 2,
            new SolverConstraint(At("C1"), ConstraintOperator.LessOrEqual) { Reference = At("D1") },
            new SolverConstraint(At("A1"), ConstraintOperator.LessOrEqual) { Expression = "E1/2" }), ct: TestContext.Current.CancellationToken);

        Assert.Equal([3, 3.5], outcome.Variables.Select(value => Math.Round(value, 8)));
        Assert.Equal(new SolverConstraintValue(3, 3), outcome.ConstraintValues[0]);
    }

    [Fact]
    public void A_stopped_run_keeps_the_best_point_and_restores_the_cells()
    {
        var engine = Model([1], ("B1", "=A1"));
        using var stop = new CancellationTokenSource();
        var seen = new StopAfterProgress(stop);
        var request = Request(SolverMethod.Evolutionary, SolverGoal.Maximum, 1, Limit("A1", ConstraintOperator.LessOrEqual, 50));

        var outcome = SolverKit.Create().Solve(engine, request, seen, stop.Token);
        var limited = SolverKit.Create().Solve(engine, request with { Options = Seeded with { MaximumIterations = 2 } }, ct: TestContext.Current.CancellationToken);

        Assert.Equal((SolverStatus.Stopped, true), (outcome.Status, outcome.Feasible));
        Assert.True(outcome.Objective >= 1);
        Assert.Equal(1, engine.GetValue(At("A1")).AsNumber());
        Assert.Equal((SolverStatus.IterationLimit, true, 2), (limited.Status, limited.Feasible, limited.Iterations));
    }

    [Fact]
    public void An_error_in_the_objective_is_reported_with_its_cell()
    {
        var engine = Model([1], ("B1", "=A1+1/0"));

        foreach (var method in Enum.GetValues<SolverMethod>())
        {
            var outcome = SolverKit.Create().Solve(engine, Request(method, SolverGoal.Maximum, 1), ct: TestContext.Current.CancellationToken);
            Assert.Equal((SolverStatus.ErrorValue, At("B1")), (outcome.Status, outcome.Culprit));
        }
    }

    private sealed class StopAfterProgress(CancellationTokenSource stop) : IProgress<SolverProgress>
    {
        public void Report(SolverProgress value) => stop.Cancel();
    }
}
