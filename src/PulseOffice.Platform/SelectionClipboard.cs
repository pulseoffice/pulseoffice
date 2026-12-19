namespace PulseOffice.Platform;

public interface ISelectionClipboard
{
    bool IsAvailable { get; }

    bool Owns { get; }

    void Offer(string text);

    Task<string?> ReadAsync(CancellationToken ct = default);
}

public sealed class NoSelectionClipboard : ISelectionClipboard
{
    public bool IsAvailable => false;

    public bool Owns => false;

    public void Offer(string text)
    {
    }

    public Task<string?> ReadAsync(CancellationToken ct = default) => Task.FromResult<string?>(null);
}

public interface IClipboardOwner
{
    bool IsAvailable { get; }

    bool Owns { get; }

    void Own(string text, IReadOnlyDictionary<string, byte[]> targets);
}

public sealed class NoClipboardOwner : IClipboardOwner
{
    public bool IsAvailable => false;

    public bool Owns => false;

    public void Own(string text, IReadOnlyDictionary<string, byte[]> targets)
    {
    }
}
