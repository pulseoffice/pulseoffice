using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace PulseOffice.Formats.Packaging.Encryption.Ooxml;

internal sealed class StandardEncryption
{
    private const int SpinCount = 50_000;
    private const uint FlagCryptoApi = 0x04;
    private const uint FlagAes = 0x20;
    private const uint Aes128 = 0x660E;
    private const uint Aes256 = 0x6610;

    public OoxmlDecryption Decrypt(ReadOnlySpan<byte> info, byte[] package, string password)
    {
        if (info.Length < 8) throw Invalid("header");
        var flags = U32(info, 0);
        var headerSize = (int)U32(info, 4);
        if (headerSize < 32 || 8 + headerSize + 4 > info.Length) throw Invalid("header size");
        var header = info.Slice(8, headerSize);
        var algorithm = U32(header, 8);
        var keyBits = (int)U32(header, 16);
        if ((flags & (FlagCryptoApi | FlagAes)) != (FlagCryptoApi | FlagAes) || algorithm is < Aes128 or > Aes256 || keyBits is not (128 or 192 or 256))
            return new OoxmlDecryption(OdfDecryptionStatus.Unsupported, null);

        var verifier = info[(8 + headerSize)..];
        var saltSize = (int)U32(verifier, 0);
        if (saltSize != 16 || verifier.Length < 4 + 16 + 16 + 4 + 32) throw Invalid("verifier");
        var salt = verifier.Slice(4, 16);
        var encryptedVerifier = verifier.Slice(20, 16);
        var hashSize = (int)U32(verifier, 36);
        var encryptedHash = verifier.Slice(40, 32);
        if (hashSize != 20) throw Invalid("verifier hash size");

        var key = DeriveKey(salt, password, keyBits / 8);
        using var aes = Aes.Create();
        aes.Key = key;
        var plainVerifier = aes.DecryptEcb(encryptedVerifier, PaddingMode.None);
        var plainHash = aes.DecryptEcb(encryptedHash, PaddingMode.None);
        if (!CryptographicOperations.FixedTimeEquals(SHA1.HashData(plainVerifier), plainHash.AsSpan(0, 20)))
            return new OoxmlDecryption(OdfDecryptionStatus.WrongPassword, null);

        if (package.Length < 8) throw Invalid("EncryptedPackage");
        var size = BinaryPrimitives.ReadUInt64LittleEndian(package);
        var body = package.AsSpan(8, (package.Length - 8) / 16 * 16);
        if (size > (ulong)body.Length) throw Invalid("EncryptedPackage size");
        return new OoxmlDecryption(OdfDecryptionStatus.Decrypted, aes.DecryptEcb(body, PaddingMode.None).AsSpan(0, (int)size).ToArray());
    }

    private static byte[] DeriveKey(ReadOnlySpan<byte> salt, string password, int keyBytes)
    {
        var hash = SHA1.HashData([.. salt, .. Encoding.Unicode.GetBytes(password)]);
        var buffer = new byte[24];
        for (var i = 0; i < SpinCount; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buffer, (uint)i);
            hash.CopyTo(buffer, 4);
            SHA1.HashData(buffer, hash);
        }
        hash.CopyTo(buffer, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(20), 0);
        var final = SHA1.HashData(buffer);
        var inner = new byte[64];
        var outer = new byte[64];
        inner.AsSpan().Fill(0x36);
        outer.AsSpan().Fill(0x5C);
        for (var i = 0; i < final.Length; i++)
        {
            inner[i] ^= final[i];
            outer[i] ^= final[i];
        }
        byte[] derived = [.. SHA1.HashData(inner), .. SHA1.HashData(outer)];
        return derived.AsSpan(0, keyBytes).ToArray();
    }

    private static uint U32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);

    private static InvalidDataException Invalid(string what) => new($"Invalid standard encryption header: {what}.");
}
