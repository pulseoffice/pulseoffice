namespace PulseOffice.UI.Controls.Services;

public interface IForegroundDialogs
{
    IDialogService? Current { get; }

    bool IsDialogOpen { get; }

    int OpenDialogCount { get; }

    IDisposable Enter(IDialogService dialogs, Func<bool> inFront);
}

public sealed class ForegroundDialogs : IForegroundDialogs
{
    private readonly List<Surface> _surfaces = [];

    public IDialogService? Current =>
        _surfaces.LastOrDefault(surface => surface.Dialogs.IsDialogOpen)?.Dialogs
        ?? _surfaces.LastOrDefault(surface => surface.InFront())?.Dialogs;

    public bool IsDialogOpen => _surfaces.Any(surface => surface.Dialogs.IsDialogOpen);

    public int OpenDialogCount => _surfaces.Sum(surface => OpenIn(surface.Dialogs));

    private static int OpenIn(IDialogService dialogs) =>
        dialogs is IOpenDialogCount counted ? counted.OpenDialogCount : dialogs.IsDialogOpen ? 1 : 0;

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
