using System.Globalization;

namespace PulseOffice.Shell;

public interface ISharingLockFile
{
    ShareClaim? Holder(string documentPath);

    DateTime? WrittenAt(string documentPath);

    bool Claim(string documentPath);

    bool Release(string documentPath);
}

public sealed class SharingLockFile(IRecoveryOwnership ownership) : ISharingLockFile
{
    private static readonly TimeSpan BeingWritten = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan StartTolerance = TimeSpan.FromSeconds(2);

    private readonly LockFileFormat _format = new();

    public ShareClaim? Holder(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        var path = PathOf(documentPath);
        if (!File.Exists(path)) return null;

        try
        {
            var text = ReadHead(path);
            if (text.Length == 0 && LeftEmpty(path)) return null;
            if (_format.Read(text) is not { } claim) return Unknown(path);
            var owned = Owned(claim);
            return claim with { IsMine = owned, IsStale = owned && !HeldByThisProcess(claim) };
        }
        catch (Exception failure) when (failure is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return new ShareClaim(string.Empty, string.Empty, DateTimeOffset.MinValue);
        }
    }

    public DateTime? WrittenAt(string documentPath) =>
        new FileInfo(PathOf(documentPath)) is { Exists: true } file ? file.LastWriteTimeUtc : null;

    public bool Claim(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        var held = Holder(documentPath);
        if (held is { IsMine: false }) return false;
        if (held is not null && HeldByThisProcess(held)) return true;

        var lockPath = PathOf(documentPath);
        var claim = new ShareClaim(Environment.UserName, Environment.MachineName, DateTimeOffset.Now, ownership.Current);

        try
        {
            if (held is not null || LeftEmpty(lockPath)) File.Delete(lockPath);
            using var stream = new FileStream(lockPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            using var writer = new StreamWriter(stream);
            writer.Write(_format.Write(claim));
            return true;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public bool Release(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);

        if (Holder(documentPath) is not { IsMine: true }) return false;

        try
        {
            File.Delete(PathOf(documentPath));
            return true;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static string PathOf(string documentPath) =>
        Path.Combine(
            Path.GetDirectoryName(documentPath) ?? string.Empty,
            string.Create(CultureInfo.InvariantCulture, $".~lock.{Path.GetFileName(documentPath)}#"));

    private static bool LeftEmpty(string path) =>
        new FileInfo(path) is { Exists: true, Length: 0 } file && DateTime.UtcNow - file.LastWriteTimeUtc > BeingWritten;

    private static ShareClaim Unknown(string path) => new(string.Empty, string.Empty, new DateTimeOffset(File.GetLastWriteTimeUtc(path)));

    private bool Owned(ShareClaim claim) =>
        claim is { SameAccount: true, Process: { } process } && (HeldByThisProcess(claim) || !ownership.IsAlive(process));

    private bool HeldByThisProcess(ShareClaim claim) =>
        claim.Process is { } process
        && ownership.Current is var current
        && process.ProcessId == current.ProcessId
        && (process.Started - current.Started).Duration() <= StartTolerance;

    private string ReadHead(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var buffer = new char[LockFileFormat.MaximumLength];
        var read = reader.ReadBlock(buffer, 0, buffer.Length);
        return new string(buffer, 0, read);
    }
}
