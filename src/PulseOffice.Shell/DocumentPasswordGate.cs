using Microsoft.Extensions.Logging;
using System.IO.Compression;
using PulseOffice.Formats.Packaging.Encryption;
using PulseOffice.Formats.Packaging.Encryption.Ooxml;
using PulseOffice.Formats.Packaging.Encryption.OpenPgp;
using PulseOffice.UI.Controls.Prompts;

namespace PulseOffice.Shell;

public sealed record UnlockedDocument(MemoryStream Package, OdfProtection? Protection);

public enum UnlockOutcome { Unlocked, Cancelled, Unsupported }

public sealed record ProtectionChoice(OdfProtection? Protection);

public interface IDocumentPasswordGate
{
    Task<(UnlockOutcome Outcome, UnlockedDocument? Document)> UnlockAsync(MemoryStream buffer, string documentName, CancellationToken ct);

    Task<(UnlockOutcome Outcome, UnlockedDocument? Document)> UnlockAsync(MemoryStream buffer, string documentName, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct) =>
        UnlockAsync(buffer, documentName, ct);

    Task<ProtectionChoice?> ChooseProtectionAsync(string documentName, bool isProtected, bool allowsRecipients, CancellationToken ct);

    bool CanProtect(MemoryStream package, OdfProtection protection);

    bool CanProtectFile(string path);

    bool IsProtected(string path);

    MemoryStream Protect(MemoryStream package, OdfProtection protection);

    Task<bool> CommitAsync(MemoryStream package, OdfProtection? protection, Func<MemoryStream, Task> commit);
}

public sealed class DocumentPasswordGate(
    IOdfPackageEncryption encryption,
    IOoxmlPackageEncryption ooxml,
    IDocumentPasswordPrompt prompt,
    IOpenPgp openPgp,
    IOpenPgpProtectionFactory openPgpProtections,
    ILogger<DocumentPasswordGate> logger) : IDocumentPasswordGate
{
    private const long MaxKeyFileBytes = 16L * 1024 * 1024;

    public Task<(UnlockOutcome Outcome, UnlockedDocument? Document)> UnlockAsync(MemoryStream buffer, string documentName, CancellationToken ct) =>
        UnlockAsync(buffer, documentName, null, ct);

    public async Task<(UnlockOutcome Outcome, UnlockedDocument? Document)> UnlockAsync(MemoryStream buffer, string documentName, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (ooxml.IsEncrypted(buffer)) return await UnlockWithPasswordAsync(buffer, documentName, accent, OoxmlDecrypt, ct).ConfigureAwait(true);
        if (!encryption.IsEncrypted(buffer)) return (UnlockOutcome.Unlocked, new UnlockedDocument(buffer, null));
        return encryption.RequiresOpenPgp(buffer)
            ? await UnlockWithKeyAsync(buffer, documentName, accent, ct).ConfigureAwait(true)
            : await UnlockWithPasswordAsync(buffer, documentName, accent, OdfDecrypt, ct).ConfigureAwait(true);
    }

    private async Task<(UnlockOutcome, UnlockedDocument?)> UnlockWithPasswordAsync(MemoryStream buffer, string documentName, PulseOffice.Foundation.Modules.ModuleKind? accent, Func<Stream, string, OdfDecryptionResult> decrypt, CancellationToken ct)
    {
        var retry = false;
        while (true)
        {
            var password = await prompt.AskAsync(documentName, retry, accent, ct).ConfigureAwait(true);
            if (password is null) return (UnlockOutcome.Cancelled, null);

            var result = await DecryptAsync(buffer, stream => decrypt(stream, password), ct).ConfigureAwait(true);
            if (result.Status == OdfDecryptionStatus.Decrypted) return (UnlockOutcome.Unlocked, new UnlockedDocument(result.Package!, result.Protection));
            if (result.Status != OdfDecryptionStatus.WrongPassword)
            {
                logger.LogWarning("Could not decrypt {Document}: {Status}", documentName, result.Status);
                return (UnlockOutcome.Unsupported, null);
            }
            logger.LogWarning("Wrong password for {Document}", documentName);
            retry = true;
        }
    }

    private async Task<(UnlockOutcome, UnlockedDocument?)> UnlockWithKeyAsync(MemoryStream buffer, string documentName, PulseOffice.Foundation.Modules.ModuleKind? accent, CancellationToken ct)
    {
        var problem = OpenPgpKeyProblem.None;
        while (true)
        {
            if (await prompt.AskSecretKeyAsync(documentName, problem, accent, ct).ConfigureAwait(true) is not { } answer)
                return (UnlockOutcome.Cancelled, null);

            if (ReadKeyFile(answer.KeyFile) is not { } keyFile)
            {
                problem = OpenPgpKeyProblem.InvalidKeyFile;
                continue;
            }

            OdfDecryptionResult result;
            try
            {
                result = await DecryptAsync(buffer, stream => encryption.Decrypt(stream, new OpenPgpSecretKey(keyFile, answer.Passphrase)), ct).ConfigureAwait(true);
            }
            finally
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(keyFile);
            }

            switch (result.Status)
            {
                case OdfDecryptionStatus.Decrypted:
                    return (UnlockOutcome.Unlocked, new UnlockedDocument(result.Package!, result.Protection));
                case OdfDecryptionStatus.WrongPassword:
                    problem = OpenPgpKeyProblem.WrongPassphrase;
                    break;
                case OdfDecryptionStatus.NoMatchingKey:
                    problem = OpenPgpKeyProblem.NoMatchingKey;
                    break;
                case OdfDecryptionStatus.InvalidKeyFile:
                    problem = OpenPgpKeyProblem.InvalidKeyFile;
                    break;
                default:
                    return (UnlockOutcome.Unsupported, null);
            }
        }
    }

    public async Task<ProtectionChoice?> ChooseProtectionAsync(string documentName, bool isProtected, bool allowsRecipients, CancellationToken ct)
    {
        var problem = OpenPgpKeyProblem.None;
        while (true)
        {
            switch (await prompt.AskProtectionAsync(documentName, isProtected, allowsRecipients, problem, ct).ConfigureAwait(true))
            {
                case null:
                    return null;
                case PasswordRequest password:
                    return new ProtectionChoice(password.Password is null ? null : new PasswordProtection(password.Password));
                case RecipientsRequest recipients:
                    var found = new List<OpenPgpRecipient>();
                    foreach (var path in recipients.KeyFiles)
                    {
                        if (ReadKeyFile(path) is not { } bytes) continue;
                        try
                        {
                            found.AddRange(openPgp.ReadRecipients(bytes));
                        }
                        catch (InvalidDataException)
                        {
                        }
                    }

                    if (found.Count > 0) return new ProtectionChoice(openPgpProtections.ForRecipients(found));
                    problem = OpenPgpKeyProblem.InvalidKeyFile;
                    break;
            }
        }
    }

    private OdfDecryptionResult OdfDecrypt(Stream stream, string password) => encryption.Decrypt(stream, new OdfPassword(password));

    private OdfDecryptionResult OoxmlDecrypt(Stream stream, string password) => ooxml.Decrypt(stream, password);

    private Task<OdfDecryptionResult> DecryptAsync(MemoryStream buffer, Func<Stream, OdfDecryptionResult> decrypt, CancellationToken ct)
    {
        buffer.Position = 0;
        return Task.Run(() =>
        {
            try
            {
                return decrypt(buffer);
            }
            catch (InvalidDataException)
            {
                return new OdfDecryptionResult(OdfDecryptionStatus.Unsupported, null);
            }
        }, ct);
    }

    private byte[]? ReadKeyFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= MaxKeyFileBytes ? File.ReadAllBytes(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public bool CanProtect(MemoryStream package, OdfProtection protection)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(protection);
        if (protection is PasswordProtection && ooxml.IsOfficeOpenXml(package)) return true;
        return IsOpenDocument(package);
    }

    public bool CanProtectFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return IsOpenDocument(file) || ooxml.IsOfficeOpenXml(file) || ooxml.IsEncrypted(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool IsOpenDocument(Stream package)
    {
        var origin = package.Position;
        try
        {
            using var archive = new ZipArchive(package, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.GetEntry("mimetype") is not { } mimetype || archive.GetEntry("META-INF/manifest.xml") is null) return false;
            using var reader = new StreamReader(mimetype.Open());
            return reader.ReadToEnd().StartsWith("application/vnd.oasis.opendocument.", StringComparison.Ordinal);
        }
        catch (InvalidDataException)
        {
            return false;
        }
        finally
        {
            package.Position = origin;
        }
    }

    public bool IsProtected(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            using var file = File.OpenRead(path);
            return ooxml.IsEncrypted(file) || encryption.IsEncrypted(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return false;
        }
    }

    public async Task<bool> CommitAsync(MemoryStream package, OdfProtection? protection, Func<MemoryStream, Task> commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        package.Position = 0;
        if (protection is null || !CanProtect(package, protection))
        {
            await commit(package).ConfigureAwait(true);
            return protection is null;
        }

        using var protectedPackage = Protect(package, protection);
        await commit(protectedPackage).ConfigureAwait(true);
        return true;
    }

    public MemoryStream Protect(MemoryStream package, OdfProtection protection)
    {
        package.Position = 0;
        return protection is PasswordProtection password && ooxml.IsOfficeOpenXml(package)
            ? ooxml.Encrypt(package, password.Password)
            : encryption.Encrypt(package, protection);
    }
}
