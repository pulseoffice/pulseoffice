using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Desktop.Startup;

public sealed class ImmediateStartupLaunch(ILogger logger, long startedAt) : IStartupLaunch
{
    public bool Stepped => false;

    public IStartupProgress Begin(Application application) =>
        new WeightedStartupProgress(new MeasuredStartupStepWeights(), new NoStartupProgressDisplay(), TimeProvider.System, logger, startedAt);

    public Task YieldAsync() => Task.CompletedTask;

    public void Contribute(IServiceCollection services)
    {
    }
}
