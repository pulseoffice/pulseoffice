namespace PulseOffice.UI.Controls.Services;

public interface IUnsavedWork
{
    bool HasUnsavedWork { get; }

    Task<bool> ResolveUnsavedWorkAsync();
}

public interface IUnsavedWorkRegistry
{
    IReadOnlyList<IUnsavedWork> Pending { get; }

    IDisposable Register(IUnsavedWork work);
}

public sealed class UnsavedWorkRegistry : IUnsavedWorkRegistry
{
    private readonly List<IUnsavedWork> _open = [];

    public IReadOnlyList<IUnsavedWork> Pending => [.. _open.Where(work => work.HasUnsavedWork)];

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
