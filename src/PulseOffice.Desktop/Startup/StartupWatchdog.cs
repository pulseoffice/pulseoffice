using Microsoft.Extensions.Logging;

namespace PulseOffice.Desktop.Startup;

public interface IInterfaceThreadProbe
{
    void Post(Action reached);
}

public sealed class DispatcherThreadProbe : IInterfaceThreadProbe
{
    public void Post(Action reached) => Avalonia.Threading.Dispatcher.UIThread.Post(reached, Avalonia.Threading.DispatcherPriority.Send);
}

public sealed class StartupWatchdog : IStartupProgress
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly IStartupProgress _inner;
    private readonly IInterfaceThreadProbe _probe;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly ManualResetEventSlim _stopped = new();
    private StartupStep? _step;
    private long _enteredAt;
    private long? _probeSentAt;
    private long _probeAnsweredAt;
    private Thread? _thread;

    public StartupWatchdog(IStartupProgress inner, IInterfaceThreadProbe probe, TimeProvider time, ILogger logger)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _probeAnsweredAt = _time.GetTimestamp();
    }

    public void Start()
    {
        _thread = new Thread(Watch) { IsBackground = true, Name = "Startup watchdog", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Enter(StartupStep step)
    {
        lock (_gate)
        {
            _step = step;
            _enteredAt = _time.GetTimestamp();
        }
        _inner.Enter(step);
    }

    public void Finish()
    {
        Stop();
        _inner.Finish();
    }

    public void Abandon()
    {
        Stop();
        _inner.Abandon();
    }

    public void Report()
    {
        StartupStep step;
        long enteredAt;
        long? probeSentAt;
        long probeAnsweredAt;
        lock (_gate)
        {
            if (_step is not { } current) return;
            step = current;
            enteredAt = _enteredAt;
            probeSentAt = _probeSentAt;
            probeAnsweredAt = _probeAnsweredAt;
        }

        var now = _time.GetTimestamp();
        var interfaceThread = probeSentAt is { } sent
            ? $"not responding for {_time.GetElapsedTime(sent, now).TotalSeconds:0} s"
            : $"responsive ({_time.GetElapsedTime(probeAnsweredAt, now).TotalSeconds:0} s since it last answered)";
        ThreadPool.GetAvailableThreads(out var workers, out _);
        ThreadPool.GetMaxThreads(out var maxWorkers, out _);
        _logger.LogWarning(
            "Startup still in step {Step} after {Elapsed} s; interface thread {InterfaceThread}; pool threads busy {Busy}, queued items {Queued}; assemblies loaded {Assemblies}",
            step, Math.Round(_time.GetElapsedTime(enteredAt, now).TotalSeconds), interfaceThread,
            maxWorkers - workers, ThreadPool.PendingWorkItemCount, AppDomain.CurrentDomain.GetAssemblies().Length);

        if (probeSentAt is not null) return;
        lock (_gate) _probeSentAt = now;
        _probe.Post(() =>
        {
            lock (_gate)
            {
                _probeSentAt = null;
                _probeAnsweredAt = _time.GetTimestamp();
            }
        });
    }

    private void Watch()
    {
        while (!_stopped.Wait(Interval))
        {
            try
            {
                Report();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Startup watchdog report failed");
            }
        }
    }

    private void Stop()
    {
        lock (_gate) _step = null;
        _stopped.Set();
    }
}
