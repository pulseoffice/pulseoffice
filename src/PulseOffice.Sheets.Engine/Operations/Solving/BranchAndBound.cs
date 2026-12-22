namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed record RelaxedSolution(SolverStatus Status, double[]? Point = null, double Cost = double.PositiveInfinity, SolverSensitivity? Sensitivity = null);

public interface ISolverRelaxation
{
    RelaxedSolution Solve(double[] lower, double[] upper, double[] start);
}

public interface IBranchAndBound
{
    SolverSolution Solve(SolverProblem problem, SolverRun run, ISolverRelaxation relaxation);
}

public sealed class BranchAndBound : IBranchAndBound
{
    private const double Integrality = 1e-5;

    private sealed record Node(double[] Lower, double[] Upper, double[] Start, double Bound);

    public SolverSolution Solve(SolverProblem problem, SolverRun run, ISolverRelaxation relaxation)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(relaxation);

        var root = Tightened(problem);
        if (!problem.HasIntegers)
        {
            var single = relaxation.Solve(root.Lower, root.Upper, root.Start);
            return new SolverSolution(single.Status, single.Point, single.Sensitivity);
        }

        var open = new Stack<Node>();
        open.Push(root);
        var incumbent = default(RelaxedSolution);
        var exact = true;

        while (open.Count > 0)
        {
            if (!run.Continues()) return new SolverSolution(run.Limit!.Value, incumbent?.Point);
            var node = open.Pop();
            if (Pruned(node.Bound, incumbent, run)) continue;
            if (Enumerable.Range(0, problem.Dimension).Any(index => node.Lower[index] > node.Upper[index])) continue;

            var relaxed = relaxation.Solve(node.Lower, node.Upper, node.Start);
            if (run.Limit is { } limit) return new SolverSolution(limit, incumbent?.Point);
            if (relaxed.Status == SolverStatus.Unbounded) return new SolverSolution(SolverStatus.Unbounded);
            if (relaxed.Point is not { } point || relaxed.Status == SolverStatus.Infeasible) continue;
            exact &= relaxed.Status == SolverStatus.Optimal;
            if (Pruned(relaxed.Cost, incumbent, run)) continue;

            if (Fractional(problem, point) is { } variable)
            {
                Branch(open, node, relaxed, variable, Math.Floor(point[variable]), Math.Ceiling(point[variable]));
                continue;
            }

            var settled = Rounded(problem, point);
            if (Repeated(problem, settled) is { } pair)
            {
                Separate(open, node, relaxed, pair.First, pair.Second, settled[pair.First]);
                continue;
            }

            var evaluated = problem.Evaluate(settled);
            if (problem.IsFeasible(evaluated))
            {
                if (incumbent is null || evaluated.Cost < incumbent.Cost) incumbent = relaxed with { Point = settled, Cost = evaluated.Cost };
            }
            else if (Fixed(problem, node, relaxed, settled) is { } pinned) open.Push(pinned);
        }

        return incumbent is null
            ? new SolverSolution(SolverStatus.Infeasible)
            : new SolverSolution(exact ? SolverStatus.Optimal : SolverStatus.Converged, incumbent.Point);
    }

    private Node Tightened(SolverProblem problem)
    {
        double[] lower = [.. problem.Lower], upper = [.. problem.Upper];
        for (var index = 0; index < problem.Dimension; index++)
        {
            if (!problem.IsInteger[index]) continue;
            lower[index] = Math.Ceiling(lower[index] - Integrality);
            upper[index] = Math.Floor(upper[index] + Integrality);
        }

        return new Node(lower, upper, problem.Clamped(problem.Start, lower, upper), double.NegativeInfinity);
    }

    private bool Pruned(double bound, RelaxedSolution? incumbent, SolverRun run) =>
        incumbent is not null
        && bound >= incumbent.Cost - Math.Max(run.Options.IntegerTolerance * Math.Abs(incumbent.Cost), 1e-9 * (1 + Math.Abs(incumbent.Cost)));

    private int? Fractional(SolverProblem problem, double[] point)
    {
        int? chosen = null;
        var farthest = Integrality;
        for (var index = 0; index < problem.Dimension; index++)
        {
            if (!problem.IsInteger[index]) continue;
            var distance = Math.Abs(point[index] - Math.Round(point[index]));
            if (distance <= farthest) continue;
            farthest = distance;
            chosen = index;
        }

        return chosen;
    }

    private double[] Rounded(SolverProblem problem, double[] point) =>
        [.. point.Select((value, index) => problem.IsInteger[index] ? Math.Round(value) : value)];

    private (int First, int Second)? Repeated(SolverProblem problem, double[] point)
    {
        foreach (var group in problem.DifferentGroups)
            for (var first = 0; first < group.Count; first++)
                for (var second = first + 1; second < group.Count; second++)
                    if (point[group[first]] == point[group[second]]) return (group[first], group[second]);
        return null;
    }

    private void Branch(Stack<Node> open, Node node, RelaxedSolution relaxed, int variable, double below, double above)
    {
        var down = Child(node, relaxed, variable, node.Lower[variable], below);
        var up = Child(node, relaxed, variable, above, node.Upper[variable]);
        var nearer = relaxed.Point![variable] - below < above - relaxed.Point[variable];
        open.Push(nearer ? up : down);
        open.Push(nearer ? down : up);
    }

    private void Separate(Stack<Node> open, Node node, RelaxedSolution relaxed, int first, int second, double value)
    {
        open.Push(Child(node, relaxed, first, node.Lower[first], value - 1));
        open.Push(Child(node, relaxed, first, value + 1, node.Upper[first]));
        var held = Child(node, relaxed, first, value, value);
        open.Push(Child(held, relaxed, second, held.Lower[second], value - 1));
        open.Push(Child(held, relaxed, second, value + 1, held.Upper[second]));
    }

    private Node? Fixed(SolverProblem problem, Node node, RelaxedSolution relaxed, double[] settled)
    {
        var alreadyFixed = true;
        double[] lowers = [.. node.Lower], uppers = [.. node.Upper];
        for (var index = 0; index < problem.Dimension; index++)
        {
            if (!problem.IsInteger[index]) continue;
            alreadyFixed &= node.Lower[index] == settled[index] && node.Upper[index] == settled[index];
            lowers[index] = uppers[index] = settled[index];
        }
        return alreadyFixed ? null : new Node(lowers, uppers, settled, relaxed.Cost);
    }

    private Node Child(Node node, RelaxedSolution relaxed, int variable, double lower, double upper)
    {
        double[] lowers = [.. node.Lower], uppers = [.. node.Upper];
        lowers[variable] = Math.Max(lowers[variable], lower);
        uppers[variable] = Math.Min(uppers[variable], upper);
        double[] start = [.. relaxed.Point!];
        if (lowers[variable] <= uppers[variable]) start[variable] = Math.Clamp(start[variable], lowers[variable], uppers[variable]);
        return new Node(lowers, uppers, start, relaxed.Cost);
    }
}
