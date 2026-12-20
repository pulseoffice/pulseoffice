namespace PulseOffice.UI.Controls.Services;

public interface IUnsavedWork
{
    bool HasUnsavedWork { get; }

    Task<bool> ResolveUnsavedWorkAsync();
}

public interface IUnsavedWorkRegistry
{
    IReadOnlyList<IUnsavedWork> Pending { get; }

    IReadOnlyList<IUnsavedWork> PendingIn(object window) => Pending;

    IDisposable Register(IUnsavedWork work);
}

public sealed class UnsavedWorkRegistry : IUnsavedWorkRegistry
{
    private readonly List<IUnsavedWork> _open = [];

    public IReadOnlyList<IUnsavedWork> Pending => [.. _open.Where(work => work.HasUnsavedWork)];

    public IReadOnlyList<IUnsavedWork> PendingIn(object window) =>
        [.. Pending.Where(work => work is not Avalonia.Visual shown || Avalonia.Controls.TopLevel.GetTopLevel(shown) is not { } root || ReferenceEquals(root, window))];

    public IDisposable Register(IUnsavedWork work)
    {
        ArgumentNullException.ThrowIfNull(work);
        _open.Add(work);
        return new Registration(_open, work);
    }

    private sealed class Registration(List<IUnsavedWork> open, IUnsavedWork work) : IDisposable
    {
        public void Dispose() => open.Remove(work);
    }
}
