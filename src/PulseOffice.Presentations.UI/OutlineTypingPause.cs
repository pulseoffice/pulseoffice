using Avalonia.Threading;

namespace PulseOffice.Presentations.UI;

public sealed class OutlineTypingPause
{
    private readonly DispatcherTimer _timer;
    private Action? _pending;

    public OutlineTypingPause(TimeSpan delay)
    {
        _timer = new DispatcherTimer { Interval = delay };
        _timer.Tick += (_, _) => Flush();
    }

    public void Restart(Action action)
    {
        _pending = action;
        _timer.Stop();
        _timer.Start();
    }

    public void Flush()
    {
        _timer.Stop();
        var pending = _pending;
        _pending = null;
        pending?.Invoke();
    }
}
