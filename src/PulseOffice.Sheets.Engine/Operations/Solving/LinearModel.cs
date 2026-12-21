namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed record LinearModel(double[] Costs, double Constant, double[][] Rows, double[] Rights);

public sealed record LinearReading(LinearModel? Model, SolverStatus Status = SolverStatus.Optimal, SheetCell? Culprit = null);

public interface ILinearModelReader
{
    LinearReading Read(SolverProblem problem, SolverRequestCells cells);
}

public sealed record SolverRequestCells(SheetCell? Objective, IReadOnlyList<SolverConstraint> Constraints)
{
    public SheetCell? Of(SolverRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Constraint == SolverRow.ObjectiveTarget ? Objective : Constraints[row.Constraint].Cell;
    }
}

public sealed class LinearModelReader : ILinearModelReader
{
    private const double Agreement = 1e-7;
    private readonly double[] _spreads = [1, 7, 100, 1000];

    public LinearReading Read(SolverProblem problem, SolverRequestCells cells)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(cells);

        var origin = problem.Clamped(new double[problem.Dimension]);
        var atOrigin = problem.Evaluate(origin);
        if (!atOrigin.IsValid) return new LinearReading(null, SolverStatus.ErrorValue, atOrigin.Culprit);

        var costs = new double[problem.Dimension];
        var rows = problem.Rows.Select(_ => new double[problem.Dimension]).ToArray();
        for (var variable = 0; variable < problem.Dimension; variable++)
        {
            var step = Step(problem, origin, variable);
            if (step == 0) continue;
            double[] probe = [.. origin];
            probe[variable] += step;
            var moved = problem.Evaluate(probe);
            if (!moved.IsValid) return new LinearReading(null, SolverStatus.ErrorValue, moved.Culprit);
            costs[variable] = Cleaned((moved.Cost - atOrigin.Cost) / step);
            for (var row = 0; row < rows.Length; row++)
                rows[row][variable] = Cleaned((moved.Residuals[row] - atOrigin.Residuals[row]) / step);
        }

        var model = new LinearModel(costs, atOrigin.Cost - Product(costs, origin), rows,
            [.. rows.Select((row, index) => Product(row, origin) - atOrigin.Residuals[index])]);
        return Verified(problem, cells, model, origin);
    }

    private LinearReading Verified(SolverProblem problem, SolverRequestCells cells, LinearModel model, double[] origin)
    {
        var random = new Random(1);
        foreach (var point in Probes(problem, origin, random))
        {
            var actual = problem.Evaluate(point);
            if (!actual.IsValid) return new LinearReading(null, SolverStatus.ErrorValue, actual.Culprit);
            if (Differs(actual.Cost, model.Costs, point, model.Constant)) return new LinearReading(null, SolverStatus.NotLinear, cells.Objective);
            for (var row = 0; row < model.Rows.Length; row++)
                if (Differs(actual.Residuals[row], model.Rows[row], point, -model.Rights[row]))
                    return new LinearReading(null, SolverStatus.NotLinear, cells.Of(problem.Rows[row]));
        }

        return new LinearReading(model);
    }

    private IEnumerable<double[]> Probes(SolverProblem problem, double[] origin, Random random)
    {
        yield return problem.Clamped(problem.Start);
        foreach (var spread in _spreads)
            yield return problem.Clamped([.. origin.Select(value => value + spread * (2 * random.NextDouble() - 0.6))]);
    }

    private bool Differs(double actual, double[] coefficients, double[] point, double constant)
    {
        var predicted = constant;
        var scale = 1 + Math.Abs(constant);
        for (var index = 0; index < point.Length; index++)
        {
            var term = coefficients[index] * point[index];
            predicted += term;
            scale += Math.Abs(term);
        }

        return Math.Abs(actual - predicted) > Agreement * Math.Max(scale, 1e-6 * Math.Abs(actual));
    }

    private double Step(SolverProblem problem, double[] origin, int variable)
    {
        var above = problem.Upper[variable] - origin[variable];
        var below = origin[variable] - problem.Lower[variable];
        return above >= below ? Math.Min(above, 1) : -Math.Min(below, 1);
    }

    private double Cleaned(double coefficient)
    {
        var rounded = Math.Round(coefficient, 9);
        return Math.Abs(rounded - coefficient) <= 1e-13 * Math.Max(1, Math.Abs(coefficient)) ? rounded : coefficient;
    }

    private double Product(double[] first, double[] second)
    {
        var total = 0.0;
        for (var index = 0; index < first.Length; index++) total += first[index] * second[index];
        return total;
    }
}
