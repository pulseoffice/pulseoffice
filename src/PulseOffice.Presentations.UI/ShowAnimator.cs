using System.Diagnostics;
using Avalonia.Threading;

namespace PulseOffice.Presentations.UI;

public sealed class ShowAnimator
{
    private readonly ShowEffectLoop _loop = new();
    private DispatcherTimer? _timer;
    private Action? _finish;

    public bool IsRunning { get; private set; }

    public int Runs { get; private set; }

    public void Finish() => _finish?.Invoke();

    public void Loop(Action<int> onFrame) => _loop.Start(onFrame);

    public void Run(int durationMs, Action<double> onFrame, Action onDone)
    {
        ArgumentNullException.ThrowIfNull(onFrame);
        ArgumentNullException.ThrowIfNull(onDone);
        Stop();
        IsRunning = true;
        Runs++;

        var clock = Stopwatch.StartNew();
        void End()
        {
            Stop();
            onDone();
        }

        _finish = () =>
        {
            onFrame(1.0);
            End();
        };
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) =>
        {
            var progress = Math.Min(1.0, clock.ElapsedMilliseconds / (double)durationMs);
            onFrame(progress);
            if (progress >= 1.0) End();
        };
        _timer.Start();
    }

    public void Stop()
    {
        _loop.Stop();
        _timer?.Stop();
        _timer = null;
        _finish = null;
        IsRunning = false;
    }
}
