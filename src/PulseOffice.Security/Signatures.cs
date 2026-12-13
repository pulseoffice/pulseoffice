using System.Security.Cryptography.X509Certificates;

namespace PulseOffice.Security;

public enum SignatureStatus
{
    Valid,
    Broken,
    UntrustedCertificate,
    ExpiredCertificate,
    UnverifiableInTime,
    Unknown,
}

public sealed record SignerIdentity(string Name, string Issuer, string Thumbprint, DateTimeOffset NotAfter)
{
    public static SignerIdentity From(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);

        return new SignerIdentity(
            Readable(certificate.Subject),
            Readable(certificate.Issuer),
            certificate.Thumbprint,
            certificate.NotAfter);
    }

    private static string Readable(string distinguishedName)
    {
        foreach (var part in distinguishedName.Split(',', StringSplitOptions.TrimEntries))
            if (part.StartsWith("CN=", StringComparison.OrdinalIgnoreCase))
                return part[3..];

        return distinguishedName;
    }
}

public sealed record DocumentSignature(
    SignerIdentity Signer,
    DateTimeOffset SignedOn,
    SignatureStatus Status,
    IReadOnlyList<string> SignedParts)
{
    public bool IsTrusted => Status == SignatureStatus.Valid;
}

public interface ICertificateSource
{
    IReadOnlyList<X509Certificate2> Personal();

    CertificateFileReading FromFile(string path, string? password);
}

public enum CertificateFileStatus { Opened, WrongPassword, Unusable }

public sealed record CertificateFileReading(CertificateFileStatus Status, X509Certificate2? Certificate = null);

public sealed class CertificateSource : ICertificateSource
{
    public IReadOnlyList<X509Certificate2> Personal()
    {
        try
        {
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);

            return [.. store.Certificates
                .Where(certificate => certificate.HasPrivateKey)
                .Where(certificate => certificate.NotAfter > DateTime.Now)
                .OrderBy(certificate => certificate.Subject, StringComparer.CurrentCulture)];
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or PlatformNotSupportedException)
        {
            return [];
        }
    }

    private readonly IReadOnlyList<X509KeyStorageFlags> _storages = [X509KeyStorageFlags.EphemeralKeySet, X509KeyStorageFlags.DefaultKeySet];

    private const long MaximumFileBytes = 10L * 1024 * 1024;
    private const int InvalidPassword = unchecked((int)0x80070056);

    private readonly Pkcs12LoaderLimits _limits = new()
    {
        MacIterationLimit = 2_000_000,
        IndividualKdfIterationLimit = 2_000_000,
        TotalKdfIterationLimit = 6_000_000,
    };

    public CertificateFileReading FromFile(string path, string? password)
    {
        foreach (var storage in _storages)
        {
            try
            {
                if (new FileInfo(path) is not { Exists: true, Length: <= MaximumFileBytes }) return new CertificateFileReading(CertificateFileStatus.Unusable);

                var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password, storage, _limits);
                if (certificate.HasPrivateKey) return new CertificateFileReading(CertificateFileStatus.Opened, certificate);

                certificate.Dispose();
                return new CertificateFileReading(CertificateFileStatus.Unusable);
            }
            catch (PlatformNotSupportedException)
            {
            }
            catch (System.Security.Cryptography.CryptographicException ex)
            {
                return new CertificateFileReading(ex.HResult == InvalidPassword ? CertificateFileStatus.WrongPassword : CertificateFileStatus.Unusable);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return new CertificateFileReading(CertificateFileStatus.Unusable);
            }
        }

        return new CertificateFileReading(CertificateFileStatus.Unusable);
    }
}
