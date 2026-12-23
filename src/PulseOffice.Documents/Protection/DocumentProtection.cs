using System.Security.Cryptography;
using System.Text;

namespace PulseOffice.Documents.Protection;

public enum DocumentRestriction
{
    None,
    ReadOnly,
    Comments,
    TrackedChanges,
    Forms,
}

public sealed record ProtectionKey(string Algorithm, byte[] Hash)
{
    public const string Odf = "odf";

    public const string LegacyPrefix = "legacy-";

    public bool IsLegacyWord => Algorithm.StartsWith(LegacyPrefix, StringComparison.Ordinal);

    public byte[] Salt { get; init; } = [];

    public int SpinCount { get; init; }

    public ProtectionKey? Word { get; init; }

    public bool IsWord => Algorithm != Odf;

    public ProtectionKey? ForWord => IsWord ? this : Word;
}

public sealed record MarkProtection(bool Fields, bool Bookmarks)
{
    public static readonly MarkProtection None = new(false, false);
}

public sealed record DocumentProtection(DocumentRestriction Restriction, ProtectionKey? Key)
{
    public static readonly DocumentProtection None = new(DocumentRestriction.None, null);

    public bool IsActive => Restriction != DocumentRestriction.None;
}

public interface IProtectionKeys
{
    ProtectionKey Create(string password);

    ProtectionKey WordKey(string password);

    byte[] Digest(string password);

    bool Matches(ProtectionKey? key, string? password);

    bool Matches(byte[]? digest, string? password);
}

public sealed class ProtectionKeys : IProtectionKeys
{
    private const int MaxSpinCount = 10_000_000;

    private const int WordSpinCount = 100_000;

    public ProtectionKey Create(string password) => new(ProtectionKey.Odf, Digest(password)) { Word = WordKey(password) };

    public ProtectionKey WordKey(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        using var algorithm = SHA512.Create();
        var current = algorithm.ComputeHash([.. salt, .. Encoding.Unicode.GetBytes(password)]);
        var buffer = new byte[current.Length + 4];
        for (var iteration = 0; iteration < WordSpinCount; iteration++)
        {
            current.CopyTo(buffer, 0);
            BitConverter.TryWriteBytes(buffer.AsSpan(current.Length), iteration);
            current = algorithm.ComputeHash(buffer);
        }
        return new ProtectionKey("SHA-512", current) { Salt = salt, SpinCount = WordSpinCount };
    }

    public byte[] Digest(string password) => SHA256.HashData(Encoding.UTF8.GetBytes(password));

    public bool Matches(byte[]? digest, string? password)
    {
        if (digest is null) return true;
        if (password is null) return false;
        return digest.Length switch
        {
            20 => Same(SHA1.HashData(Encoding.UTF8.GetBytes(password)), digest)
                  || Same(SHA1.HashData(Encoding.BigEndianUnicode.GetBytes(password)), digest)
                  || Same(SHA1.HashData(Encoding.Unicode.GetBytes(password)), digest),
            32 => Same(SHA256.HashData(Encoding.UTF8.GetBytes(password)), digest),
            _ => false,
        };
    }

    public bool Matches(ProtectionKey? key, string? password)
    {
        if (key is null) return true;
        if (password is null) return false;
        if (!key.IsWord) return Matches(key.Hash, password);
        if (key.SpinCount is < 0 or > MaxSpinCount) return false;
        using var algorithm = Algorithm(key.IsLegacyWord ? key.Algorithm[ProtectionKey.LegacyPrefix.Length..] : key.Algorithm);
        if (algorithm is null) return false;
        var typed = key.IsLegacyWord ? LegacyWordVerifier(password) : password;
        var current = algorithm.ComputeHash([.. key.Salt, .. Encoding.Unicode.GetBytes(typed)]);
        var buffer = new byte[current.Length + 4];
        for (var iteration = 0; iteration < key.SpinCount; iteration++)
        {
            current.CopyTo(buffer, 0);
            BitConverter.TryWriteBytes(buffer.AsSpan(current.Length), iteration);
            current = algorithm.ComputeHash(buffer);
        }
        return Same(current, key.Hash);
    }

    private HashAlgorithm? Algorithm(string name) => name.ToUpperInvariant() switch
    {
        "SHA-512" => SHA512.Create(),
        "SHA-384" => SHA384.Create(),
        "SHA-256" => SHA256.Create(),
        "SHA-1" => SHA1.Create(),
        _ => null,
    };

    private static readonly int[] InitialCode = [0xE1F0, 0x1D0F, 0xCC9C, 0x84C0, 0x110C, 0x0E10, 0xF1CE, 0x313E, 0x1872, 0xE139, 0xD40F, 0x84F9, 0x280C, 0xA96A, 0x4EC3];

    private static readonly int[,] EncryptionMatrix =
    {
        { 0xAEFC, 0x4DD9, 0x9BB2, 0x2745, 0x4E8A, 0x9D14, 0x2A09 },
        { 0x7B61, 0xF6C2, 0xFDA5, 0xEB6B, 0xC6F7, 0x9DCF, 0x2BBF },
        { 0x4563, 0x8AC6, 0x05AD, 0x0B5A, 0x16B4, 0x2D68, 0x5AD0 },
        { 0x0375, 0x06EA, 0x0DD4, 0x1BA8, 0x3750, 0x6EA0, 0xDD40 },
        { 0xD849, 0xA0B3, 0x5147, 0xA28E, 0x553D, 0xAA7A, 0x44D5 },
        { 0x6F45, 0xDE8A, 0xAD35, 0x4A4B, 0x9496, 0x390D, 0x721A },
        { 0xEB23, 0xC667, 0x9CEF, 0x29FF, 0x53FE, 0xA7FC, 0x5FD9 },
        { 0x47D3, 0x8FA6, 0x0F6D, 0x1EDA, 0x3DB4, 0x7B68, 0xF6D0 },
        { 0xB861, 0x60E3, 0xC1C6, 0x93AD, 0x377B, 0x6EF6, 0xDDEC },
        { 0x45A0, 0x8B40, 0x06A1, 0x0D42, 0x1A84, 0x3508, 0x6A10 },
        { 0xAA51, 0x4483, 0x8906, 0x022D, 0x045A, 0x08B4, 0x1168 },
        { 0x76B4, 0xED68, 0xCAF1, 0x85C3, 0x1BA7, 0x374E, 0x6E9C },
        { 0x3730, 0x6E60, 0xDCC0, 0xA9A1, 0x4363, 0x86C6, 0x1DAD },
        { 0x3331, 0x6662, 0xCCC4, 0x89A9, 0x0373, 0x06E6, 0x0DCC },
        { 0x1021, 0x2042, 0x4084, 0x8108, 0x1231, 0x2462, 0x48C4 },
    };

    private string LegacyWordVerifier(string password)
    {
        var truncated = password.Length > 15 ? password[..15] : password;
        if (truncated.Length == 0) return "00000000";
        var bytes = truncated.Select(character => (byte)((character & 0xFF) != 0 ? character & 0xFF : character >> 8)).ToArray();
        var high = InitialCode[bytes.Length - 1];
        for (var index = 0; index < bytes.Length; index++)
        {
            var row = 15 - bytes.Length + index;
            for (var bit = 0; bit < 7; bit++)
                if ((bytes[index] & (1 << bit)) != 0) high ^= EncryptionMatrix[row, bit];
        }
        var low = 0;
        for (var index = bytes.Length - 1; index >= 0; index--)
            low = (((low >> 14) & 1) | ((low << 1) & 0x7FFF)) ^ bytes[index];
        low = (((low >> 14) & 1) | ((low << 1) & 0x7FFF)) ^ bytes.Length ^ 0xCE4B;
        var key = (high << 16) | low;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{key & 0xFF:X2}{(key >> 8) & 0xFF:X2}{(key >> 16) & 0xFF:X2}{(key >> 24) & 0xFF:X2}");
    }

    private bool Same(byte[] first, byte[] second) => CryptographicOperations.FixedTimeEquals(first, second);
}
