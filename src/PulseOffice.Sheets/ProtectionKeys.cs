using System.Globalization;
using System.Security.Cryptography;

namespace PulseOffice.Sheets;

public interface IProtectionKeys
{
    string Create(string password);
}

public sealed class PortableProtectionKeys : IProtectionKeys
{
    private const string Algorithm = "SHA-512";
    private const int SpinCount = 100_000;
    private const int SaltLength = 16;

    public string Create(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        using var sha = SHA512.Create();
        var hash = AgileExcelKey.Spin(sha, salt, password, SpinCount);
        var ooxml = string.Create(CultureInfo.InvariantCulture,
            $"{PasswordKey.OoxmlPrefix}{Algorithm}:{SpinCount}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}");
        return PasswordKey.Pair(WorkbookProtection.Hash(password), ooxml);
    }
}
