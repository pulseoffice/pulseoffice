using Avalonia.Threading;

namespace PulseOffice.Shell;

public sealed class CoalescedRefresh(Action refresh)
{
    private bool _pending;
    private bool _stopped;

    public void Request()
    {
        if (_pending || _stopped) return;
        _pending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _pending = false;
            if (!_stopped) refresh();
        }, DispatcherPriority.Normal);
    }

    public void Stop() => _stopped = true;
}
