using PulseOffice.Sheets.Engine.Operations.Solving;
using PulseOffice.Sheets.Engine.Recalculation;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record SolverLimit(double? Lower, double ObjectiveAtLower, double? Upper, double ObjectiveAtUpper);

public interface ISolverTrial
{
    SolverOutcome Solve(SolverRequest request, IProgress<SolverProgress>? progress, CancellationToken ct);

    IReadOnlyList<SolverLimit> Limits(SolverRequest request, SolverOutcome outcome, CancellationToken ct);
}

public interface ISolverSandbox
{
    ISolverTrial Open(CalculationEngine engine);
}

public sealed class SolverSandbox(IWorkbookCopier copier, ICalculationEngineFactory engines, ISolver solver) : ISolverSandbox
{
    public ISolverTrial Open(CalculationEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var copy = copier.Copy(engine.Workbook);
        copy.Changes.IsRecording = false;
        return new Trial(copy, engine, engines, solver);
    }

    private sealed class Trial(Workbook copy, CalculationEngine original, ICalculationEngineFactory engines, ISolver solver) : ISolverTrial
    {
        private const double Farthest = 1e12;
        private CalculationEngine? _engine;

        public SolverOutcome Solve(SolverRequest request, IProgress<SolverProgress>? progress, CancellationToken ct) =>
            solver.Solve(Engine(ct), request, progress, ct);

        public IReadOnlyList<SolverLimit> Limits(SolverRequest request, SolverOutcome outcome, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(outcome);
            var problem = new SolverProblem(Engine(ct), request);
            double[] point = [.. outcome.Variables];
            var limits = new List<SolverLimit>();
            for (var variable = 0; variable < problem.Dimension; variable++)
            {
                ct.ThrowIfCancellationRequested();
                var (lower, atLower) = Reach(problem, point, variable, -1);
                var (upper, atUpper) = Reach(problem, point, variable, 1);
                limits.Add(new SolverLimit(lower, atLower, upper, atUpper));
            }

            problem.RawObjective(problem.Start);
            return limits;
        }

        private CalculationEngine Engine(CancellationToken ct)
        {
            if (_engine is { } ready) return ready;
            var engine = engines.Create(copy);
            engine.Pivots = original.Pivots;
            engine.Web = original.Web;
            engine.Labels = original.Labels;
            engine.RecalculateAllObserving(ct);
            return _engine = engine;
        }

        private (double? Limit, double Objective) Reach(SolverProblem problem, double[] point, int variable, int direction)
        {
            var origin = point[variable];
            var bound = direction < 0 ? problem.Lower[variable] : problem.Upper[variable];
            double inside = origin, outside;
            if (double.IsFinite(bound))
            {
                if (Holds(bound)) return (bound, At(bound));
                outside = bound;
            }
            else
            {
                var step = Math.Max(1, Math.Abs(origin));
                while (step < Farthest && Holds(origin + direction * step)) step *= 2;
                if (step >= Farthest) return (null, double.NaN);
                outside = origin + direction * step;
            }

            for (var halving = 0; halving < 60; halving++)
            {
                var middle = (inside + outside) / 2;
                if (Holds(middle)) inside = middle;
                else outside = middle;
            }

            if (Math.Abs(inside - origin) <= 1e-5 * (1 + Math.Abs(origin))) inside = origin;
            return (inside, At(inside));

            double[] Moved(double value)
            {
                double[] moved = [.. point];
                moved[variable] = value;
                return moved;
            }

            bool Holds(double value) => problem.IsFeasible(problem.Evaluate(Moved(value)));

            double At(double value) => problem.RawObjective(Moved(value));
        }
    }
}
