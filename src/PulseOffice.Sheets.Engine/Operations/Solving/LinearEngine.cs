namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed class LinearEngine(ILinearModelReader models, IBranchAndBound branching) : ISolverEngine
{
    public SolverMethod Method => SolverMethod.Linear;

    public SolverSolution Solve(SolverProblem problem, SolverRun run)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(run);
        var reading = models.Read(problem, problem.Cells);
        return reading.Model is { } model
            ? branching.Solve(problem, run, new LinearRelaxation(problem, run, model))
            : new SolverSolution(reading.Status, Culprit: reading.Culprit);
    }
}

internal sealed class LinearRelaxation(SolverProblem problem, SolverRun run, LinearModel model) : ISolverRelaxation
{
    private sealed record Column(int Variable, double Sign, double Origin, int Twin);

    public RelaxedSolution Solve(double[] lower, double[] upper, double[] start)
    {
        var columns = Columns(lower, upper);
        var rows = new List<double[]>();
        var rights = new List<double>();
        var equality = new List<bool>();
        var scales = new double[model.Rows.Length];

        for (var row = 0; row < model.Rows.Length; row++)
        {
            var coefficients = columns.Select(column => column.Sign * model.Rows[row][column.Variable]).ToArray();
            var right = model.Rights[row] - columns.Where(column => column.Twin < 0 || column.Sign > 0).Sum(column => model.Rows[row][column.Variable] * column.Origin);
            var largest = problem.Options.AutomaticScaling ? coefficients.Select(Math.Abs).DefaultIfEmpty().Max() : 1;
            scales[row] = largest > 0 ? largest : 1;
            rows.Add([.. coefficients.Select(coefficient => coefficient / scales[row])]);
            rights.Add(right / scales[row]);
            equality.Add(problem.Rows[row].IsEquality);
        }

        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            if (column.Twin >= 0 || !double.IsFinite(lower[column.Variable]) || !double.IsFinite(upper[column.Variable])) continue;
            var bound = new double[columns.Count];
            bound[index] = 1;
            rows.Add(bound);
            rights.Add(upper[column.Variable] - lower[column.Variable]);
            equality.Add(false);
        }

        if (rows.Count == 0)
        {
            rows.Add(new double[columns.Count]);
            rights.Add(0);
            equality.Add(false);
        }

        var tableau = new SimplexTableau([.. rows], [.. rights], [.. equality]);
        var result = tableau.Solve([.. columns.Select(column => column.Sign * model.Costs[column.Variable])], run.Step);
        return result switch
        {
            SimplexResult.Infeasible => new RelaxedSolution(SolverStatus.Infeasible),
            SimplexResult.Unbounded => new RelaxedSolution(SolverStatus.Unbounded),
            SimplexResult.Interrupted => new RelaxedSolution(run.Limit ?? SolverStatus.Stopped),
            _ => Read(tableau, columns, scales, lower, upper),
        };
    }

    private RelaxedSolution Read(SimplexTableau tableau, List<Column> columns, double[] scales, double[] lower, double[] upper)
    {
        var point = new double[problem.Dimension];
        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            if (column.Twin < 0 || column.Sign > 0) point[column.Variable] += column.Origin;
            point[column.Variable] += column.Sign * tableau.Value(index);
        }

        point = problem.Clamped(point, lower, upper);
        var cost = model.Constant;
        for (var index = 0; index < point.Length; index++) cost += model.Costs[index] * point[index];
        return new RelaxedSolution(SolverStatus.Optimal, point, cost, problem.HasIntegers ? null : Sensitivity(tableau, columns, scales));
    }

    private SolverSensitivity Sensitivity(SimplexTableau tableau, List<Column> columns, double[] scales)
    {
        var direction = problem.Direction;
        var duals = scales.Select((scale, row) => tableau.Dual(row) / scale).ToArray();
        var variables = new List<SolverVariableSensitivity>();
        for (var variable = 0; variable < problem.Dimension; variable++)
        {
            var index = columns.FindIndex(column => column.Variable == variable);
            var twin = columns[index].Twin;
            var used = twin >= 0 && tableau.Value(twin) > 0 ? twin : index;
            var (decrease, increase) = tableau.CostRange(used, columns[used].Twin);
            var cost = model.Costs[variable];
            var reduced = cost - Enumerable.Range(0, duals.Length).Sum(row => duals[row] * model.Rows[row][variable]);
            var turned = columns[used].Sign * direction < 0;
            variables.Add(new SolverVariableSensitivity(
                Settled(direction * reduced), direction * cost, turned ? decrease : increase, turned ? increase : decrease));
        }

        var constraints = new List<SolverConstraintSensitivity>();
        for (var row = 0; row < duals.Length; row++)
        {
            var source = problem.Rows[row];
            if (source.Constraint == SolverRow.ObjectiveTarget) continue;
            var (decrease, increase) = tableau.RightRange(row);
            (decrease, increase) = (decrease * scales[row], increase * scales[row]);
            constraints.Add(new SolverConstraintSensitivity(source.Constraint, Settled(direction * duals[row] * source.Sign),
                source.Sign < 0 ? decrease : increase, source.Sign < 0 ? increase : decrease));
        }

        return new SolverSensitivity(true, variables, constraints);
    }

    private double Settled(double value) => Math.Abs(value) < 1e-10 ? 0 : value;

    private List<Column> Columns(double[] lower, double[] upper)
    {
        var columns = new List<Column>();
        for (var variable = 0; variable < problem.Dimension; variable++)
        {
            if (double.IsFinite(lower[variable])) columns.Add(new Column(variable, 1, lower[variable], -1));
            else if (double.IsFinite(upper[variable])) columns.Add(new Column(variable, -1, upper[variable], -1));
            else
            {
                columns.Add(new Column(variable, 1, 0, columns.Count + 1));
                columns.Add(new Column(variable, -1, 0, columns.Count - 1));
            }
        }

        return columns;
    }
}
