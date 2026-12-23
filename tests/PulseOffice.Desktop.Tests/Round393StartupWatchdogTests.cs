using Microsoft.Extensions.Logging;
using PulseOffice.Desktop.Composition;
using PulseOffice.Desktop.Startup;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round393StartupWatchdogTests
{
    private sealed class ManualTime : TimeProvider
    {
        public long Now { get; set; }

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Now;
    }

    private sealed class HeldProbe : IInterfaceThreadProbe
    {
        public List<Action> Posted { get; } = [];

        public void Post(Action reached) => Posted.Add(reached);
    }

    private sealed class SilentProgress : IStartupProgress
    {
        public void Enter(StartupStep step)
        {
        }

        public void Finish()
        {
        }

        public void Abandon()
        {
        }
    }

    private sealed class Lines : ILogger
    {
        public List<string> Written { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Written.Add(formatter(state, exception));
    }

    [Fact]
    public void An_unfinished_step_is_named_and_a_silent_interface_thread_is_reported()
    {
        var time = new ManualTime();
        var probe = new HeldProbe();
        var log = new Lines();
        var watchdog = new StartupWatchdog(new SilentProgress(), probe, time, log);

        watchdog.Enter(StartupStep.Services);
        time.Now = 10_000;
        watchdog.Report();
        time.Now = 20_000;
        watchdog.Report();

        Assert.Contains("Services", log.Written[0], StringComparison.Ordinal);
        Assert.Contains("not responding for 10 s", log.Written[1], StringComparison.Ordinal);
        Assert.Single(probe.Posted);

        probe.Posted[0]();
        watchdog.Finish();
        watchdog.Report();
        Assert.Equal(2, log.Written.Count);
    }

    [Fact]
    public void The_app_does_not_validate_every_registration_before_the_first_window()
    {
        Assert.False(ServiceConfiguration.StartupProviderOptions.ValidateOnBuild);
        Assert.True(ServiceConfiguration.ProviderOptions.ValidateOnBuild);
    }
}
