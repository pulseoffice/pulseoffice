using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Security;

namespace PulseOffice.Formats;

public sealed class MacroSignatureXml
{
    public XElement Element(XName name, MacroSignature signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        return new XElement(name,
            new XAttribute("signer", signature.Signer.Name),
            new XAttribute("issuer", signature.Signer.Issuer),
            new XAttribute("thumbprint", signature.Signer.Thumbprint),
            new XAttribute("not-after", signature.Signer.NotAfter.ToString("O", CultureInfo.InvariantCulture)),
            new XAttribute("signed-on", signature.SignedOn.ToString("O", CultureInfo.InvariantCulture)),
            new XAttribute("value", signature.Value),
            signature.Certificate is { } certificate ? new XAttribute("certificate", certificate) : null);
    }

    public MacroSignature? From(XElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.Attribute("value")?.Value is not { Length: > 0 } value) return null;

        var signer = new SignerIdentity(
            element.Attribute("signer")?.Value ?? string.Empty,
            element.Attribute("issuer")?.Value ?? string.Empty,
            element.Attribute("thumbprint")?.Value ?? string.Empty,
            Moment(element.Attribute("not-after")?.Value));

        if (element.Attribute("certificate")?.Value is { Length: > 0 } raw)
        {
            try
            {
                using var certificate = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(Convert.FromBase64String(raw));
                signer = SignerIdentity.From(certificate);
            }
            catch (Exception ex) when (ex is FormatException or System.Security.Cryptography.CryptographicException)
            {
            }
        }

        return new MacroSignature(signer, Moment(element.Attribute("signed-on")?.Value), value)
        {
            Certificate = element.Attribute("certificate")?.Value,
        };
    }

    private DateTimeOffset Moment(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? value
            : DateTimeOffset.MinValue;
}
