namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed class EvolutionaryEngine : ISolverEngine
{
    private const int SteadyGenerations = 150;
    private const double Crossover = 0.9;
    private const double SwapRate = 0.5;

    private sealed record Member(double[] Genes, SolverPoint Point, double Violation);

    public SolverMethod Method => SolverMethod.Evolutionary;

    public SolverSolution Solve(SolverProblem problem, SolverRun run)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(run);

        var options = problem.Options;
        var random = new Random(options.RandomSeed == 0 ? Environment.TickCount : options.RandomSeed);
        var (lower, upper) = Ranges(problem);
        var population = Founders(problem, run, random, lower, upper);
        if (population.Count == 0) return new SolverSolution(run.Limit!.Value);
        if (population.All(member => !member.Point.IsValid)) return new SolverSolution(SolverStatus.ErrorValue, Culprit: population[0].Point.Culprit);

        var steady = 0;
        var status = SolverStatus.Converged;
        var best = Best(population);
        while (true)
        {
            if (!run.Step())
            {
                status = run.Limit!.Value;
                break;
            }

            for (var index = 0; index < population.Count && run.Continues(); index++)
            {
                var child = Grown(problem, Offspring(problem, population, index, best, random, lower, upper, options.MutationRate));
                if (Beats(child, population[index])) population[index] = child;
            }

            var leader = Best(population);
            if (leader.Point.Cost < -1e15 && problem.IsFeasible(leader.Point)) return new SolverSolution(SolverStatus.Unbounded);
            steady = Improved(leader, best, options.Convergence) ? 0 : steady + 1;
            best = leader;
            if (steady >= SteadyGenerations || run.SinceImprovement.TotalSeconds >= options.StallSeconds) break;
        }

        if (run.Continues()) best = Polished(problem, run, best);
        return run.Best is null && status == SolverStatus.Converged
            ? new SolverSolution(SolverStatus.Infeasible)
            : new SolverSolution(run.Limit ?? status, best.Point.IsValid ? best.Point.Values : null);
    }

    private (double[] Lower, double[] Upper) Ranges(SolverProblem problem)
    {
        double[] lower = [.. problem.Lower], upper = [.. problem.Upper];
        for (var index = 0; index < problem.Dimension; index++)
        {
            var reach = Math.Max(10, 10 * Math.Abs(problem.Start[index]));
            if (double.IsInfinity(lower[index])) lower[index] = Math.Min(problem.Start[index], double.IsInfinity(upper[index]) ? problem.Start[index] : upper[index]) - reach;
            if (double.IsInfinity(upper[index])) upper[index] = Math.Max(problem.Start[index], lower[index]) + reach;
        }

        return (lower, upper);
    }

    private List<Member> Founders(SolverProblem problem, SolverRun run, Random random, double[] lower, double[] upper)
    {
        var population = new List<Member> { Grown(problem, problem.Clamped(problem.Start)) };
        while (population.Count < Math.Max(problem.Options.PopulationSize, 5) && run.Continues())
            population.Add(Grown(problem, [.. lower.Select((from, index) => from + random.NextDouble() * (upper[index] - from))]));
        return population;
    }

    private Member Grown(SolverProblem problem, double[] genes)
    {
        var values = problem.Clamped([.. genes.Select((gene, index) => problem.IsInteger[index] ? Math.Round(gene) : gene)]);
        foreach (var group in problem.DifferentGroups)
        {
            var rank = 0;
            foreach (var index in group.OrderBy(index => genes[index]).ThenBy(index => index)) values[index] = ++rank;
        }

        var point = problem.Evaluate(values);
        return new Member(genes, point, problem.IsFeasible(point) ? 0 : Math.Max(problem.Violation(point), double.Epsilon));
    }

    private bool Beats(Member challenger, Member holder) =>
        challenger.Violation < holder.Violation || challenger.Violation == holder.Violation && challenger.Point.Cost <= holder.Point.Cost;

    private Member Best(List<Member> population) => population.Aggregate((best, member) => Beats(member, best) ? member : best);

    private bool Improved(Member leader, Member previous, double convergence) =>
        leader.Violation < previous.Violation || previous.Point.Cost - leader.Point.Cost > convergence * 1e-2 * (1e-6 + Math.Abs(previous.Point.Cost));

    private double[] Offspring(
        SolverProblem problem, List<Member> population, int parent, Member best, Random random, double[] lower, double[] upper, double mutation)
    {
        double[] genes = [.. population[parent].Genes];
        var (first, second, third) = (Pick(), Pick(), Pick());
        var anchor = random.NextDouble() < 0.5 ? best.Genes : first;
        var weight = 0.4 + 0.5 * random.NextDouble();
        var forced = random.Next(genes.Length);
        for (var index = 0; index < genes.Length; index++)
        {
            if (index == forced || random.NextDouble() < Crossover) genes[index] = anchor[index] + weight * (second[index] - third[index]);
            if (random.NextDouble() < mutation / Math.Max(1, genes.Length / 4.0)) genes[index] = lower[index] + random.NextDouble() * (upper[index] - lower[index]);
            if (genes[index] < problem.Lower[index] || genes[index] > problem.Upper[index])
                genes[index] = problem.Lower[index] >= problem.Upper[index] ? problem.Lower[index]
                    : Math.Clamp(genes[index], problem.Lower[index], problem.Upper[index]);
        }

        foreach (var group in problem.DifferentGroups)
        {
            if (group.Count < 2 || random.NextDouble() >= SwapRate) continue;
            foreach (var index in group) genes[index] = best.Point.IsValid && random.NextDouble() < 0.5 ? best.Genes[index] : population[parent].Genes[index];
            var (one, other) = (group[random.Next(group.Count)], group[random.Next(group.Count)]);
            (genes[one], genes[other]) = (genes[other], genes[one]);
        }

        return genes;

        double[] Pick() => population[random.Next(population.Count)].Genes;
    }

    private Member Polished(SolverProblem problem, SolverRun run, Member best)
    {
        var grouped = problem.DifferentGroups.SelectMany(group => group).ToHashSet();
        double[] steps = [.. best.Point.Values.Select((value, index) => problem.IsInteger[index] ? 1 : Math.Max(1e-2, Math.Abs(value) * 0.05))];
        for (var round = 0; round < 60 && run.Continues(); round++)
        {
            var moved = false;
            for (var index = 0; index < steps.Length && run.Continues(); index++)
            {
                if (grouped.Contains(index)) continue;
                foreach (var direction in new[] { 1, -1 })
                {
                    double[] genes = [.. best.Point.Values];
                    genes[index] += direction * steps[index];
                    if (genes[index] < problem.Lower[index] || genes[index] > problem.Upper[index]) continue;
                    var tried = Grown(problem, genes);
                    if (!Strictly(tried, best)) continue;
                    best = tried;
                    moved = true;
                    break;
                }
            }

            foreach (var group in problem.DifferentGroups)
                for (var first = 0; first < group.Count; first++)
                    for (var second = first + 1; second < group.Count && run.Continues(); second++)
                    {
                        double[] genes = [.. best.Point.Values];
                        (genes[group[first]], genes[group[second]]) = (genes[group[second]], genes[group[first]]);
                        var tried = Grown(problem, genes);
                        if (!Strictly(tried, best)) continue;
                        best = tried;
                        moved = true;
                    }

            if (moved) continue;
            for (var index = 0; index < steps.Length; index++)
                if (!problem.IsInteger[index]) steps[index] /= 4;
        }

        return best;
    }

    private bool Strictly(Member challenger, Member holder) =>
        challenger.Violation < holder.Violation || challenger.Violation == holder.Violation && challenger.Point.Cost < holder.Point.Cost;
}
