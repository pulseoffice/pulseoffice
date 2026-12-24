namespace PulseOffice.Shell;

public sealed record ShareClaim(string User, string Machine, DateTimeOffset Taken, RecoveryOwner? Process = null)
{
    public bool IsMine { get; init; }

    public bool IsStale { get; init; }

    public string? PossiblyOf { get; init; }

    public bool SameAccount => string.Equals(User, Environment.UserName, StringComparison.Ordinal)
        && string.Equals(Machine, Environment.MachineName, StringComparison.Ordinal);

    public bool SameHolder(ShareClaim other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return string.Equals(User, other.User, StringComparison.Ordinal) && string.Equals(Machine, other.Machine, StringComparison.Ordinal);
    }
}

public interface IDocumentSharing
{
    ShareClaim? Holder(string documentPath);

    bool Claim(string documentPath);

    bool Release(string documentPath);
}

public sealed class FileDocumentSharing(ISharingLockFile lockFile, IOfficeOwnerFile ownerFile) : IDocumentSharing
{
    private readonly CanonicalPaths _canonical = new();

    public ShareClaim? Holder(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        var target = _canonical.Of(documentPath);
        var held = lockFile.Holder(target);
        if (held is { IsMine: false }) return held;
        if (!string.Equals(target, documentPath, StringComparison.Ordinal) && lockFile.Holder(documentPath) is { IsMine: false } besideLink) return besideLink;
        return ownerFile.Holder(target) is { IsMine: false } office ? office : held;
    }

    public bool Claim(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        var target = _canonical.Of(documentPath);
        var replaceAbandoned = ownerFile.Holder(target) is { IsStale: true };
        if (!lockFile.Claim(target)) return false;
        ownerFile.Claim(target, replaceAbandoned);
        return true;
    }

    public bool Release(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        var target = _canonical.Of(documentPath);
        ownerFile.Release(target);
        return lockFile.Release(target);
    }
}
