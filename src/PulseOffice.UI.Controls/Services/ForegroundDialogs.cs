namespace PulseOffice.UI.Controls.Services;

public interface IForegroundDialogs
{
    IDialogService? Current { get; }

    bool IsDialogOpen { get; }

    IDisposable Enter(IDialogService dialogs, Func<bool> inFront);
}

public sealed class ForegroundDialogs : IForegroundDialogs
{
    private readonly List<Surface> _surfaces = [];

    public IDialogService? Current =>
        _surfaces.LastOrDefault(surface => surface.Dialogs.IsDialogOpen)?.Dialogs
        ?? _surfaces.LastOrDefault(surface => surface.InFront())?.Dialogs;

    public bool IsDialogOpen => _surfaces.Any(surface => surface.Dialogs.IsDialogOpen);

    public IDisposable Enter(IDialogService dialogs, Func<bool> inFront)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(inFront);

        var surface = new Surface(dialogs, inFront, _surfaces);
        _surfaces.Add(surface);
        return surface;
    }

    private sealed class Surface(IDialogService dialogs, Func<bool> inFront, List<Surface> owner) : IDisposable
    {
        public IDialogService Dialogs { get; } = dialogs;

        public Func<bool> InFront { get; } = inFront;

        public void Dispose() => owner.Remove(this);
    }
}
