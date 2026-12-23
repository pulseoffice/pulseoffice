using Microsoft.Extensions.Logging;

namespace PulseOffice.Desktop.Startup;

public sealed class WeightedStartupProgress(
    IStartupStepWeights weights, IStartupProgressDisplay display, TimeProvider time, ILogger logger, long started) : IStartupProgress
{
    private StartupStep? _current;
    private long _enteredAt = started;
    private readonly long _startedAt = started;

    public double Fraction { get; private set; }

    public void Enter(StartupStep step)
    {
        Close(time.GetTimestamp());
        _current = step;
        _enteredAt = time.GetTimestamp();
        logger.LogInformation("Startup step {Step} started", step);
        Fraction = Math.Max(Fraction, weights.StartOf(step));
        display.Show(Fraction, step);
    }

    public void Finish()
    {
        var now = time.GetTimestamp();
        Close(now);
        Fraction = 1;
        if (_current is { } last) display.Show(Fraction, last);
        logger.LogInformation("Startup finished {Elapsed} ms after the process started", time.GetElapsedTime(_startedAt, now).TotalMilliseconds);
        _current = null;
        display.Close();
    }

    public void Abandon()
    {
        logger.LogWarning("Startup abandoned during step {Step}", _current);
        _current = null;
        display.Close();
    }

    private void Close(long now)
    {
        if (_current is not { } step) return;
        logger.LogInformation("Startup step {Step} took {Elapsed} ms", step, time.GetElapsedTime(_enteredAt, now).TotalMilliseconds);
    }
}
