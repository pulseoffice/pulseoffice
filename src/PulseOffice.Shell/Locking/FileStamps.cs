using System.Security.Cryptography;

namespace PulseOffice.Shell;

public sealed record FileStamp(DateTime WrittenUtc, long Length, string Digest);

public interface IFileStamps
{
    DateTime? WrittenAt(string path);

    FileStamp Of(DateTime writtenUtc, MemoryStream content);

    Task<FileStamp?> CurrentAsync(string path, CancellationToken ct = default);

    Task<bool> ChangedAsync(string path, FileStamp known, CancellationToken ct = default);
}

public sealed class FileStamps : IFileStamps
{
    public DateTime? WrittenAt(string path)
    {
        try
        {
            return Path.IsPathFullyQualified(path) && new FileInfo(path) is { Exists: true } file ? Target(file).LastWriteTimeUtc : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public FileStamp Of(DateTime writtenUtc, MemoryStream content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var position = content.Position;
        content.Position = 0;
        var digest = Convert.ToHexString(SHA256.HashData(content));
        content.Position = position;
        return new FileStamp(writtenUtc, content.Length, digest);
    }

    public async Task<FileStamp?> CurrentAsync(string path, CancellationToken ct = default)
    {
        if (WrittenAt(path) is not { } written) return null;
        try
        {
            await using var stream = Open(path);
            return new FileStamp(written, stream.Length, await DigestAsync(stream, ct).ConfigureAwait(false));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public async Task<bool> ChangedAsync(string path, FileStamp known, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(known);
        if (WrittenAt(path) is not { } written) return false;
        try
        {
            await using var stream = Open(path);
            if (stream.Length != known.Length) return true;
            return written != known.WrittenUtc
                && !string.Equals(await DigestAsync(stream, ct).ConfigureAwait(false), known.Digest, StringComparison.Ordinal);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static FileSystemInfo Target(FileInfo file) =>
        file.LinkTarget is null ? file : file.ResolveLinkTarget(returnFinalTarget: true) ?? file;

    private static async Task<string> DigestAsync(Stream stream, CancellationToken ct) =>
        Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
}
