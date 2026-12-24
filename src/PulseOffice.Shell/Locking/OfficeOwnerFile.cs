using PulseOffice.Foundation.Identity;
using PulseOffice.Platform;

namespace PulseOffice.Shell;

public interface IOfficeOwnerFile
{
    ShareClaim? Holder(string documentPath);

    bool Claim(string documentPath, bool replaceAbandoned);

    void Release(string documentPath);
}

public sealed class OfficeOwnerFile(
    IOfficeOwnerNames names, IOwnerFileFormat format, ISharingLockFile locks, IUserIdentity identity, IHiddenFiles hidden) : IOfficeOwnerFile
{
    private static readonly TimeSpan WrittenTogether = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan ClockGrain = TimeSpan.FromSeconds(2);

    private readonly Dictionary<string, Tenancy> _held = new(StringComparer.Ordinal);

    private sealed record Tenancy(byte[] Content, HashSet<string> Documents);

    public ShareClaim? Holder(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        if (names.PathOf(documentPath) is not { } path || names.LayoutOf(documentPath) is not { } layout || !File.Exists(path)) return null;

        var content = ContentOf(path);
        if (_held.TryGetValue(path, out var tenancy) && content is not null && content.AsSpan().SequenceEqual(tenancy.Content)) return null;

        var taken = File.GetLastWriteTimeUtc(path);
        var user = content is null ? null : format.Read(content, layout);
        var namesakes = names.Namesakes(documentPath);
        if (namesakes.Any(other => locks.Holder(other) is { IsStale: false } && WrittenWithLock(taken, other))) return null;

        var abandoned = content is not null && content.AsSpan().SequenceEqual(Mine(layout))
            && namesakes.Append(documentPath).Any(document => locks.Holder(document) is { IsStale: true } && WrittenWithLock(taken, document));
        return new ShareClaim(user ?? string.Empty, string.Empty, new DateTimeOffset(taken))
        {
            IsMine = abandoned,
            IsStale = abandoned,
            PossiblyOf = namesakes.Count > 0 ? Path.GetFileName(namesakes[0]) : null,
        };
    }

    public bool Claim(string documentPath, bool replaceAbandoned)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        if (names.PathOf(documentPath) is not { } path || names.LayoutOf(documentPath) is not { } layout) return false;
        if (_held.TryGetValue(path, out var tenancy) && File.Exists(path))
        {
            tenancy.Documents.Add(documentPath);
            return true;
        }

        var content = Mine(layout);
        try
        {
            if (replaceAbandoned) File.Delete(path);
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) stream.Write(content);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        _held[path] = new Tenancy(content, new HashSet<string>(tenancy?.Documents ?? [], StringComparer.Ordinal) { documentPath });
        HideQuietly(path);
        return true;
    }

    public void Release(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        if (names.PathOf(documentPath) is not { } path || !_held.TryGetValue(path, out var tenancy)) return;
        tenancy.Documents.Remove(documentPath);
        if (tenancy.Documents.Count > 0) return;

        _held.Remove(path);
        try
        {
            if (File.Exists(path) && ContentOf(path) is { } content && content.AsSpan().SequenceEqual(tenancy.Content)) File.Delete(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
        }
    }

    private byte[] Mine(OwnerFileLayout layout) => format.Write(identity.Name is { Length: > 0 } name ? name : Environment.UserName, layout);

    private bool WrittenWithLock(DateTime ownerWritten, string document) =>
        locks.WrittenAt(document) is { } lockWritten
        && ownerWritten - lockWritten is var delay && delay >= -ClockGrain && delay <= WrittenTogether;

    private void HideQuietly(string path)
    {
        try
        {
            hidden.Hide(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static byte[]? ContentOf(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[OwnerFileFormat.ReadLimit];
            return buffer[..stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false)];
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
