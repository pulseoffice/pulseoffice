namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed class NonlinearEngine(IBranchAndBound branching) : ISolverEngine
{
    public SolverMethod Method => SolverMethod.Nonlinear;

    public SolverSolution Solve(SolverProblem problem, SolverRun run)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(run);
        var start = problem.Evaluate(problem.Clamped(problem.Start));
        var relaxation = new NonlinearRelaxation(problem, run);
        var solution = branching.Solve(problem, run, relaxation);
        return solution.Point is null && run.Best is null && !start.IsValid && relaxation.NeverValid
            ? new SolverSolution(SolverStatus.ErrorValue, Culprit: start.Culprit)
            : solution;
    }
}

internal sealed class NonlinearRelaxation(SolverProblem problem, SolverRun run) : ISolverRelaxation
{
    private const double Bottomless = -1e15;
    private const int SteadySteps = 5;
    private const int OtherStarts = 4;

    private enum Descent { Stationary, Steady, Falling, Interrupted }

    private readonly Random _random = new(problem.Options.RandomSeed == 0 ? Environment.TickCount : problem.Options.RandomSeed);

    public bool NeverValid { get; private set; } = true;

    public RelaxedSolution Solve(double[] lower, double[] upper, double[] start)
    {
        var first = problem.Clamped(start, lower, upper);
        var best = Search(lower, upper, first);
        var tries = problem.Options.MultiStart ? Math.Max(problem.Options.PopulationSize, 1)
            : best.Point is null || Untouched(best.Point, first) ? OtherStarts : 0;

        for (var attempt = 0; attempt < tries && run.Continues(); attempt++)
        {
            var found = Search(lower, upper, Elsewhere(first, lower, upper, attempt));
            if (best.Point is null || found.Status == SolverStatus.Unbounded || found.Point is not null && found.Cost < best.Cost - 1e-9 * (1 + Math.Abs(best.Cost))) best = found;
            if (best.Status == SolverStatus.Unbounded || !problem.Options.MultiStart && best.Point is { } point && !Untouched(point, first)) break;
        }

        return run.Limit is { } limit ? best with { Status = limit } : best;
    }

    private bool Untouched(double[] point, double[] start) =>
        !point.Where((value, index) => Math.Abs(value - start[index]) > 1e-7 * (1 + Math.Abs(start[index]))).Any();

    private double[] Elsewhere(double[] start, double[] lower, double[] upper, int attempt)
    {
        var point = new double[start.Length];
        for (var index = 0; index < start.Length; index++)
        {
            var reach = Math.Max(1, Math.Abs(start[index])) * Math.Pow(10, attempt % 3);
            var from = Math.Max(lower[index], start[index] - reach);
            var to = Math.Min(upper[index], start[index] + reach);
            point[index] = from + _random.NextDouble() * (to - from);
        }

        return point;
    }

    private RelaxedSolution Search(double[] lower, double[] upper, double[] start)
    {
        var current = problem.Evaluate(start);
        if (!current.IsValid) return new RelaxedSolution(SolverStatus.ErrorValue);
        NeverValid = false;

        var function = new PenalizedFunction(problem, lower, upper);
        function.Scale(current);
        var violation = Violation(current);
        var steady = false;

        for (var round = 0; round < 40; round++)
        {
            var tolerance = Math.Max(1e-7, Math.Pow(10, -2 - round));
            (current, var descent) = Descend(function, current, lower, upper, tolerance);
            if (descent == Descent.Interrupted) return new RelaxedSolution(run.Limit!.Value, Feasible(current) ? current.Values : null, current.Cost);
            if (descent == Descent.Falling)
            {
                if (Feasible(current)) return new RelaxedSolution(SolverStatus.Unbounded);
                function.Update(current, improved: false);
                current = problem.Evaluate(start);
                continue;
            }

            var remaining = Violation(current);
            var exact = remaining <= problem.Options.Precision * 0.1;
            steady |= descent == Descent.Steady;
            if (exact && (tolerance <= 1e-6 || problem.Rows.Count == 0 && round > 2)) break;
            function.Update(current, remaining <= violation * 0.25 || exact);
            violation = Math.Min(violation, remaining);
            if (function.Penalty >= 1e9 && !exact) break;
        }

        current = Tightened(current, lower, upper);
        if (!Feasible(current)) return Repaired(current, lower, upper);
        return new RelaxedSolution(steady ? SolverStatus.Converged : SolverStatus.Optimal, current.Values, current.Cost, Sensitivity(function, current));
    }

    private SolverPoint Tightened(SolverPoint point, double[] lower, double[] upper)
    {
        for (var pass = 0; pass < 6; pass++)
        {
            var binding = Enumerable.Range(0, problem.Rows.Count)
                .Where(index => problem.Rows[index].IsEquality ? point.Residuals[index] != 0 : point.Residuals[index] > 0)
                .ToArray();
            if (binding.Length == 0) return point;

            if (BoundedStep(point, binding, lower, upper) is not { } step) return point;
            var moved = problem.Evaluate(problem.Clamped([.. point.Values.Select((value, index) => value + step[index])], lower, upper));
            if (!moved.IsValid || Excess(moved) >= Excess(point)) return point;
            point = moved;
        }

        return point;
    }

    private double[]? BoundedStep(SolverPoint point, int[] binding, double[] lower, double[] upper)
    {
        var slopes = binding.Select(index => Slope(point, index)).ToArray();
        var wanted = binding.Select(index => -point.Residuals[index]).ToArray();
        var held = new bool[point.Values.Length];
        for (var attempt = 0; attempt <= held.Length; attempt++)
        {
            var free = slopes.Select(slope => slope.Select((value, index) => held[index] ? 0 : value).ToArray()).ToArray();
            if (Corrected(free, wanted) is not { } step) return null;
            var blocked = Enumerable.Range(0, step.Length)
                .Where(index => !held[index] && (step[index] < 0 && point.Values[index] + step[index] < lower[index] || step[index] > 0 && point.Values[index] + step[index] > upper[index]))
                .ToArray();
            if (blocked.Length == 0) return step;
            foreach (var index in blocked) held[index] = true;
        }

        return null;
    }

    private double Excess(SolverPoint point) => problem.Rows
        .Select((row, index) => row.IsEquality ? Math.Abs(point.Residuals[index]) : Math.Max(point.Residuals[index], 0))
        .DefaultIfEmpty().Max();

    private double[] Slope(SolverPoint point, int row)
    {
        var slope = new double[point.Values.Length];
        for (var index = 0; index < slope.Length; index++)
        {
            var nudge = 1e-6 * (1 + Math.Abs(point.Values[index]));
            var shifted = (double[])point.Values.Clone();
            shifted[index] += nudge;
            var after = problem.Evaluate(shifted);
            if (!after.IsValid) return slope;
            slope[index] = (after.Residuals[row] - point.Residuals[row]) / nudge;
        }

        return slope;
    }

    private double[]? Corrected(double[][] slopes, double[] wanted)
    {
        var count = slopes.Length;
        var system = new double[count][];
        for (var row = 0; row < count; row++)
        {
            system[row] = new double[count + 1];
            for (var column = 0; column < count; column++) system[row][column] = Dot(slopes[row], slopes[column]);
            system[row][count] = wanted[row];
        }

        for (var pivot = 0; pivot < count; pivot++)
        {
            var best = Enumerable.Range(pivot, count - pivot).MaxBy(row => Math.Abs(system[row][pivot]));
            if (Math.Abs(system[best][pivot]) < 1e-12) return null;
            (system[pivot], system[best]) = (system[best], system[pivot]);
            for (var row = 0; row < count; row++)
            {
                if (row == pivot) continue;
                var factor = system[row][pivot] / system[pivot][pivot];
                for (var column = pivot; column <= count; column++) system[row][column] -= factor * system[pivot][column];
            }
        }

        var weights = Enumerable.Range(0, count).Select(row => system[row][count] / system[row][row]).ToArray();
        var step = new double[slopes[0].Length];
        for (var row = 0; row < count; row++)
            for (var index = 0; index < step.Length; index++) step[index] += weights[row] * slopes[row][index];
        return step;
    }

    private RelaxedSolution Repaired(SolverPoint current, double[] lower, double[] upper)
    {
        var function = new PenalizedFunction(problem, lower, upper) { IgnoresCost = true };
        function.Scale(current);
        var (closest, _) = Descend(function, current, lower, upper, 1e-9);
        return Feasible(closest)
            ? new RelaxedSolution(SolverStatus.Converged, closest.Values, closest.Cost)
            : new RelaxedSolution(SolverStatus.Infeasible);
    }

    private (SolverPoint Point, Descent Outcome) Descend(PenalizedFunction function, SolverPoint current, double[] lower, double[] upper, double tolerance)
    {
        var size = problem.Dimension;
        var inverse = Identity(size);
        var value = function.Value(current);
        var gradient = function.Gradient(current);
        var fresh = true;
        var steady = 0;

        while (true)
        {
            var free = Enumerable.Range(0, size).Where(index => !Held(current.Values[index], gradient[index], lower[index], upper[index])).ToArray();
            if (free.Length == 0 || free.Max(index => Math.Abs(gradient[index])) <= tolerance) return (current, Descent.Stationary);
            if (!run.Step()) return (current, Descent.Interrupted);

            var direction = Direction(inverse, gradient, free);
            if (free.Sum(index => direction[index] * gradient[index]) >= 0)
            {
                inverse = Identity(size);
                direction = Direction(inverse, gradient, free);
                fresh = true;
            }

            var (next, reached) = Moved(function, current, value, gradient, direction, lower, upper, fresh);
            if (next is null)
            {
                if (fresh) return (current, Descent.Stationary);
                inverse = Identity(size);
                fresh = true;
                continue;
            }

            if (reached < Bottomless) return (next, Descent.Falling);
            var turned = function.Gradient(next);
            Learn(inverse, current.Values, next.Values, gradient, turned, ref fresh);
            var settled = value - reached <= problem.Options.Convergence * 1e-6 * (1 + Math.Abs(value));
            steady = settled ? steady + 1 : 0;
            (current, value, gradient) = (next, reached, turned);
            if (steady >= SteadySteps) return (current, Descent.Steady);
        }
    }

    private (SolverPoint? Point, double Value) Moved(
        PenalizedFunction function, SolverPoint from, double value, double[] gradient, double[] direction, double[] lower, double[] upper, bool expand)
    {
        var step = expand ? Math.Min(1, Math.Max(1, from.Values.Max(Math.Abs)) / direction.Max(Math.Abs)) : 1.0;
        SolverPoint? best = null;
        var bestValue = value;
        for (var attempt = 0; attempt < 50; attempt++, step /= 2)
        {
            var (point, reached) = At(step);
            var predicted = point.Values.Select((moved, index) => gradient[index] * (moved - from.Values[index])).Sum();
            if (!(reached <= value + 1e-4 * predicted) || !(reached < value)) continue;
            (best, bestValue) = (point, reached);
            break;
        }

        if (best is null) return (null, value);
        for (var doubling = 0; doubling < 80 && bestValue > Bottomless; doubling++)
        {
            step *= 2;
            var (point, reached) = At(step);
            if (!(reached < bestValue - 1e-12 * Math.Abs(bestValue))) break;
            (best, bestValue) = (point, reached);
        }

        return (best, bestValue);

        (SolverPoint Point, double Value) At(double length)
        {
            var point = problem.Evaluate(problem.Clamped([.. from.Values.Select((origin, index) => origin + length * direction[index])], lower, upper));
            return (point, function.Value(point));
        }
    }

    private bool Held(double value, double gradient, double lower, double upper) =>
        value <= lower && gradient > 0 || value >= upper && gradient < 0 || lower >= upper;

    private double[] Direction(double[][] inverse, double[] gradient, int[] free)
    {
        var direction = new double[gradient.Length];
        foreach (var row in free)
            foreach (var column in free) direction[row] -= inverse[row][column] * gradient[column];
        return direction;
    }

    private void Learn(double[][] inverse, double[] before, double[] after, double[] gradient, double[] turned, ref bool fresh)
    {
        var size = before.Length;
        double[] step = [.. after.Select((value, index) => value - before[index])];
        double[] change = [.. turned.Select((value, index) => value - gradient[index])];
        var curvature = Dot(step, change);
        var magnitude = Dot(change, change);
        if (curvature <= 1e-12 * Math.Sqrt(Dot(step, step) * magnitude) || magnitude == 0) return;
        if (fresh)
        {
            for (var index = 0; index < size; index++) inverse[index][index] = curvature / magnitude;
            fresh = false;
        }

        double[] mapped = [.. inverse.Select(row => Dot(row, change))];
        var factor = (1 + Dot(change, mapped) / curvature) / curvature;
        for (var row = 0; row < size; row++)
            for (var column = 0; column < size; column++)
                inverse[row][column] += factor * step[row] * step[column] - (mapped[row] * step[column] + step[row] * mapped[column]) / curvature;
    }

    private double Violation(SolverPoint point) => problem.Rows
        .Select((row, index) => (row.IsEquality ? Math.Abs(point.Residuals[index]) : Math.Max(point.Residuals[index], 0)) / (1 + Math.Abs(point.Rights[index])))
        .DefaultIfEmpty().Max();

    private bool Feasible(SolverPoint point) => point.IsValid && Violation(point) <= problem.Options.Precision;

    private SolverSensitivity? Sensitivity(PenalizedFunction function, SolverPoint point)
    {
        if (problem.HasIntegers) return null;
        var direction = problem.Direction;
        var multipliers = function.Multipliers;
        var (cost, rows) = function.Slopes(point);
        return new SolverSensitivity(false,
            [.. cost.Select((slope, index) => new SolverVariableSensitivity(
                Settled(direction * (slope + rows.Select((row, position) => multipliers[position] * row[index]).Sum())),
                direction * slope, double.NaN, double.NaN))],
            [.. problem.Rows.Select((row, index) => (Row: row, Index: index))
                .Where(entry => entry.Row.Constraint != SolverRow.ObjectiveTarget)
                .Select(entry => new SolverConstraintSensitivity(entry.Row.Constraint,
                    Settled(-direction * multipliers[entry.Index] * entry.Row.Sign), double.NaN, double.NaN))]);
    }

    private double Settled(double value) => Math.Abs(value) < 1e-5 ? 0 : value;

    private double[][] Identity(int size) =>
        [.. Enumerable.Range(0, size).Select(row => Enumerable.Range(0, size).Select(column => row == column ? 1.0 : 0.0).ToArray())];

    private double Dot(double[] first, double[] second)
    {
        var total = 0.0;
        for (var index = 0; index < first.Length; index++) total += first[index] * second[index];
        return total;
    }
}
