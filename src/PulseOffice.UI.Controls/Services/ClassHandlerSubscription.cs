namespace PulseOffice.UI.Controls.Services;

public sealed class ClassHandlerSubscription : IDisposable
{
    private readonly List<IDisposable> _handlers = [];
    private readonly Action _detached;

    public ClassHandlerSubscription(Action detached, params IDisposable[] handlers)
    {
        _detached = detached;
        _handlers.AddRange(handlers);
    }

    public bool IsActive => _handlers.Count > 0;

    public void Dispose()
    {
        if (!IsActive) return;
        foreach (var handler in _handlers) handler.Dispose();
        _handlers.Clear();
        _detached();
    }
}
