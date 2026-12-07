namespace PulseOffice.Desktop.Startup;

public sealed record StartupStepWeight(StartupStep Step, double Milliseconds);

public interface IStartupStepWeights
{
    double StartOf(StartupStep step);
}

public sealed class MeasuredStartupStepWeights : IStartupStepWeights
{
    public static IReadOnlyList<StartupStepWeight> Measured { get; } =
    [
        new(StartupStep.Services, 220),
        new(StartupStep.Settings, 50),
        new(StartupStep.ShellCommands, 560),
        new(StartupStep.FolioCommands, 125),
        new(StartupStep.DeckCommands, 75),
        new(StartupStep.LedgerCommands, 90),
        new(StartupStep.MainWindow, 280),
        new(StartupStep.FirstFrame, 180),
    ];

    private readonly IReadOnlyDictionary<StartupStep, double> _starts;

    public MeasuredStartupStepWeights() : this(Measured)
    {
    }

    public MeasuredStartupStepWeights(IReadOnlyList<StartupStepWeight> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        var total = weights.Sum(weight => Math.Max(0, weight.Milliseconds));
        var starts = new Dictionary<StartupStep, double>();
        var elapsed = 0.0;
        foreach (var weight in weights)
        {
            starts[weight.Step] = total > 0 ? elapsed / total : 0;
            elapsed += Math.Max(0, weight.Milliseconds);
        }
        _starts = starts;
    }

    public double StartOf(StartupStep step) => _starts.TryGetValue(step, out var start) ? start : 0;
}
