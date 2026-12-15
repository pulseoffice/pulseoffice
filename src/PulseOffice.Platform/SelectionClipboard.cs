namespace PulseOffice.Platform;

public interface ISelectionClipboard
{
    bool IsAvailable { get; }

    void Offer(string text);

    Task<string?> ReadAsync(CancellationToken ct = default);
}

public sealed class NoSelectionClipboard : ISelectionClipboard
{
    public bool IsAvailable => false;

    public void Offer(string text)
    {
    }

    public Task<string?> ReadAsync(CancellationToken ct = default) => Task.FromResult<string?>(null);
}
