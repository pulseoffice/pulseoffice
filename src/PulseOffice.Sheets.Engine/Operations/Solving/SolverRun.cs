namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed record SolverSolution(
    SolverStatus Status, double[]? Point = null, SolverSensitivity? Sensitivity = null, SheetCell? Culprit = null);

public interface ISolverEngine
{
    SolverMethod Method { get; }

    SolverSolution Solve(SolverProblem problem, SolverRun run);
}

public sealed record SolverIncumbent(double[] Point, double Cost, double RawObjective);

public sealed class SolverRun
{
    private readonly SolverOptions _options;
    private readonly TimeProvider _clock;
    private readonly IProgress<SolverProgress>? _progress;
    private readonly CancellationToken _ct;
    private readonly long _started;
    private TimeSpan _reported = TimeSpan.FromDays(-1);
    private TimeSpan _improved;

    public SolverRun(SolverOptions options, TimeProvider clock, IProgress<SolverProgress>? progress, CancellationToken ct)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _progress = progress;
        _ct = ct;
        _started = clock.GetTimestamp();
    }

    public SolverOptions Options => _options;

    public int Iterations { get; private set; }

    public TimeSpan Elapsed => _clock.GetElapsedTime(_started);

    public TimeSpan SinceImprovement => Elapsed - _improved;

    public SolverIncumbent? Best { get; private set; }

    public SolverStatus? Limit { get; private set; }

    public bool Continues()
    {
        Limit ??= _ct.IsCancellationRequested ? SolverStatus.Stopped
            : Elapsed.TotalSeconds >= _options.MaximumSeconds ? SolverStatus.TimeLimit
            : null;
        return Limit is null;
    }

    public bool Step()
    {
        if (Iterations >= _options.MaximumIterations) Limit ??= SolverStatus.IterationLimit;
        if (!Continues()) return false;
        Iterations++;
        if (_progress is null || Elapsed - _reported < TimeSpan.FromMilliseconds(100)) return true;
        _reported = Elapsed;
        _progress.Report(new SolverProgress(Iterations, Best?.RawObjective, Elapsed));
        return true;
    }

    public void Offer(double[] point, double cost, double rawObjective)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (Best is { } best && cost >= best.Cost) return;
        if (Best is null || Best.Cost - cost > _options.Convergence * (1 + Math.Abs(cost))) _improved = Elapsed;
        Best = new SolverIncumbent([.. point], cost, rawObjective);
    }
}
