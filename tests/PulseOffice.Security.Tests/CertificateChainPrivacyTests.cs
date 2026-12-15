using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PulseOffice.Security;
using Xunit;

namespace PulseOffice.Security.Tests;

public sealed class CertificateChainPrivacyTests
{
    private sealed class SeenPolicy : ChainCertificateTrust
    {
        public bool Downloads { get; private set; } = true;

        public X509RevocationMode Revocation { get; private set; } = X509RevocationMode.Online;

        protected override void Adjust(X509ChainPolicy policy)
        {
            Downloads = !policy.DisableCertificateDownloads;
            Revocation = policy.RevocationMode;
        }
    }

    [Fact]
    public void Judging_a_certificate_found_in_a_document_never_downloads_anything()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = new CertificateRequest("CN=Test", key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var trust = new SeenPolicy();

        trust.Trusted(certificate, DateTime.UtcNow);

        Assert.False(trust.Downloads);
        Assert.Equal(X509RevocationMode.Offline, trust.Revocation);
    }
}
