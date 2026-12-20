using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace PulseOffice.Formats.Packaging.Encryption.Ooxml;

internal sealed class AgileEncryption(XmlPartLoader xml)
{
    private const int SegmentSize = 4096;
    private const int SpinCount = 100_000;
    private const int MaxSpinCount = 10_000_000;
    private static readonly XNamespace Encryption = "http://schemas.microsoft.com/office/2006/encryption";
    private static readonly XNamespace PasswordKey = "http://schemas.microsoft.com/office/2006/keyEncryptor/password";
    private const string PasswordUri = "http://schemas.microsoft.com/office/2006/keyEncryptor/password";

    private static ReadOnlySpan<byte> VerifierInputBlock => [0xFE, 0xA7, 0xD2, 0x76, 0x3B, 0x4B, 0x9E, 0x79];
    private static ReadOnlySpan<byte> VerifierHashBlock => [0xD7, 0xAA, 0x0F, 0x6D, 0x30, 0x61, 0x34, 0x4E];
    private static ReadOnlySpan<byte> KeyValueBlock => [0x14, 0x6E, 0x0B, 0xE7, 0xAB, 0xAC, 0xD0, 0xD6];
    private static ReadOnlySpan<byte> HmacKeyBlock => [0x5F, 0xB2, 0xAD, 0x01, 0x0C, 0xB9, 0xE1, 0xF6];
    private static ReadOnlySpan<byte> HmacValueBlock => [0xA0, 0x67, 0x7F, 0x02, 0xB2, 0x2C, 0x84, 0x33];

    public OoxmlDecryption Decrypt(ReadOnlySpan<byte> descriptor, byte[] package, string password)
    {
        using var input = new MemoryStream(descriptor.ToArray());
        var document = xml.Load(input, LoadOptions.None);
        var keyData = Parameters.From(document.Root?.Element(Encryption + "keyData") ?? throw Invalid("keyData"));
        var encryptor = document.Root.Element(Encryption + "keyEncryptors")?.Elements(Encryption + "keyEncryptor")
            .FirstOrDefault(element => (string?)element.Attribute("uri") == PasswordUri)?.Element(PasswordKey + "encryptedKey");
        if (encryptor is null) return new OoxmlDecryption(OdfDecryptionStatus.Unsupported, null);
        var keyParameters = Parameters.From(encryptor);
        var spin = (int?)encryptor.Attribute("spinCount") ?? throw Invalid("spinCount");
        if (spin is < 0 or > MaxSpinCount) throw Invalid("spinCount");

        var passwordHash = PasswordHash(keyParameters, password, spin);
        var verifierInput = Cipher(keyParameters, Key(keyParameters, passwordHash, VerifierInputBlock), keyParameters.Salt,
            Base64(encryptor, "encryptedVerifierHashInput"), encrypt: false);
        var verifierHash = Cipher(keyParameters, Key(keyParameters, passwordHash, VerifierHashBlock), keyParameters.Salt,
            Base64(encryptor, "encryptedVerifierHashValue"), encrypt: false);
        var expected = keyParameters.Hash(verifierInput.AsSpan(0, Math.Min(verifierInput.Length, keyParameters.SaltSize)));
        if (verifierHash.Length < expected.Length || !CryptographicOperations.FixedTimeEquals(verifierHash.AsSpan(0, expected.Length), expected))
            return new OoxmlDecryption(OdfDecryptionStatus.WrongPassword, null);

        var secret = Cipher(keyParameters, Key(keyParameters, passwordHash, KeyValueBlock), keyParameters.Salt,
            Base64(encryptor, "encryptedKeyValue"), encrypt: false).AsSpan(0, keyData.KeyBytes).ToArray();

        if (document.Root.Element(Encryption + "dataIntegrity") is { } integrity && !IntegrityHolds(keyData, secret, integrity, package))
            return new OoxmlDecryption(OdfDecryptionStatus.Corrupted, null);

        return new OoxmlDecryption(OdfDecryptionStatus.Decrypted, DecryptPackage(keyData, secret, package));
    }

    public (byte[] Descriptor, byte[] Package) Encrypt(ReadOnlySpan<byte> plain, string password)
    {
        var keyData = new Parameters(16, 16, 32, HashAlgorithmName.SHA512, 64, RandomNumberGenerator.GetBytes(16));
        var keyParameters = keyData with { Salt = RandomNumberGenerator.GetBytes(16) };
        var secret = RandomNumberGenerator.GetBytes(keyData.KeyBytes);
        var verifierInput = RandomNumberGenerator.GetBytes(keyParameters.SaltSize);

        var passwordHash = PasswordHash(keyParameters, password, SpinCount);
        var encryptedInput = Cipher(keyParameters, Key(keyParameters, passwordHash, VerifierInputBlock), keyParameters.Salt, verifierInput, encrypt: true);
        var encryptedHash = Cipher(keyParameters, Key(keyParameters, passwordHash, VerifierHashBlock), keyParameters.Salt, keyParameters.Hash(verifierInput), encrypt: true);
        var encryptedKey = Cipher(keyParameters, Key(keyParameters, passwordHash, KeyValueBlock), keyParameters.Salt, secret, encrypt: true);

        var package = EncryptPackage(keyData, secret, plain);
        var hmacKey = RandomNumberGenerator.GetBytes(keyData.HashSize);
        var hmac = CryptographicOperations.HmacData(keyData.HashName, hmacKey, package);
        var encryptedHmacKey = Cipher(keyData, secret, BlockIv(keyData, HmacKeyBlock), hmacKey, encrypt: true);
        var encryptedHmacValue = Cipher(keyData, secret, BlockIv(keyData, HmacValueBlock), hmac, encrypt: true);

        var document = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(Encryption + "encryption",
                new XAttribute(XNamespace.Xmlns + "p", PasswordKey),
                new XElement(Encryption + "keyData", keyData.Attributes()),
                new XElement(Encryption + "dataIntegrity",
                    new XAttribute("encryptedHmacKey", Convert.ToBase64String(encryptedHmacKey)),
                    new XAttribute("encryptedHmacValue", Convert.ToBase64String(encryptedHmacValue))),
                new XElement(Encryption + "keyEncryptors",
                    new XElement(Encryption + "keyEncryptor", new XAttribute("uri", PasswordUri),
                        new XElement(PasswordKey + "encryptedKey",
                            new XAttribute("spinCount", SpinCount),
                            keyParameters.Attributes(),
                            new XAttribute("encryptedVerifierHashInput", Convert.ToBase64String(encryptedInput)),
                            new XAttribute("encryptedVerifierHashValue", Convert.ToBase64String(encryptedHash)),
                            new XAttribute("encryptedKeyValue", Convert.ToBase64String(encryptedKey)))))));

        using var descriptor = new MemoryStream();
        descriptor.Write([0x04, 0x00, 0x04, 0x00, 0x40, 0x00, 0x00, 0x00]);
        using (var writer = new StreamWriter(descriptor, new UTF8Encoding(false), leaveOpen: true))
            document.Save(writer, SaveOptions.DisableFormatting);
        return (descriptor.ToArray(), package);
    }

    private static bool IntegrityHolds(Parameters keyData, byte[] secret, XElement integrity, byte[] package)
    {
        var hmacKey = Cipher(keyData, secret, BlockIv(keyData, HmacKeyBlock), Base64(integrity, "encryptedHmacKey"), encrypt: false);
        var hmacValue = Cipher(keyData, secret, BlockIv(keyData, HmacValueBlock), Base64(integrity, "encryptedHmacValue"), encrypt: false);
        if (hmacKey.Length < keyData.HashSize || hmacValue.Length < keyData.HashSize) return false;
        var actual = CryptographicOperations.HmacData(keyData.HashName, hmacKey.AsSpan(0, keyData.HashSize), package);
        return CryptographicOperations.FixedTimeEquals(actual, hmacValue.AsSpan(0, actual.Length));
    }

    private static byte[] DecryptPackage(Parameters keyData, byte[] secret, byte[] package)
    {
        if (package.Length < 8) throw Invalid("EncryptedPackage");
        var size = BinaryPrimitives.ReadUInt64LittleEndian(package);
        var body = package.AsSpan(8);
        if (size > (ulong)body.Length) throw Invalid("EncryptedPackage size");
        var plain = new byte[body.Length];
        using var aes = Aes.Create();
        aes.Key = secret;
        Span<byte> index = stackalloc byte[4];
        for (var segment = 0; segment * SegmentSize < body.Length; segment++)
        {
            var chunk = body.Slice(segment * SegmentSize, Math.Min(SegmentSize, body.Length - segment * SegmentSize));
            if (chunk.Length % keyData.BlockSize != 0) throw Invalid("EncryptedPackage block");
            BinaryPrimitives.WriteUInt32LittleEndian(index, (uint)segment);
            aes.DecryptCbc(chunk, BlockIv(keyData, index), plain.AsSpan(segment * SegmentSize), PaddingMode.None);
        }
        return plain.AsSpan(0, (int)size).ToArray();
    }

    private static byte[] EncryptPackage(Parameters keyData, byte[] secret, ReadOnlySpan<byte> plain)
    {
        var padded = (plain.Length + keyData.BlockSize - 1) / keyData.BlockSize * keyData.BlockSize;
        var package = new byte[8 + padded];
        BinaryPrimitives.WriteUInt64LittleEndian(package, (ulong)plain.Length);
        var source = new byte[padded];
        plain.CopyTo(source);
        using var aes = Aes.Create();
        aes.Key = secret;
        Span<byte> index = stackalloc byte[4];
        for (var segment = 0; segment * SegmentSize < padded; segment++)
        {
            var chunk = source.AsSpan(segment * SegmentSize, Math.Min(SegmentSize, padded - segment * SegmentSize));
            BinaryPrimitives.WriteUInt32LittleEndian(index, (uint)segment);
            aes.EncryptCbc(chunk, BlockIv(keyData, index), package.AsSpan(8 + segment * SegmentSize), PaddingMode.None);
        }
        return package;
    }

    private static byte[] PasswordHash(Parameters parameters, string password, int spin)
    {
        var hash = parameters.Hash([.. parameters.Salt, .. Encoding.Unicode.GetBytes(password)]);
        var buffer = new byte[4 + hash.Length];
        for (var i = 0; i < spin; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buffer, (uint)i);
            hash.CopyTo(buffer, 4);
            CryptographicOperations.HashData(parameters.HashName, buffer, hash);
        }
        return hash;
    }

    private static byte[] Key(Parameters parameters, byte[] passwordHash, ReadOnlySpan<byte> block) =>
        Fit(parameters.Hash([.. passwordHash, .. block]), parameters.KeyBytes);

    private static byte[] BlockIv(Parameters parameters, ReadOnlySpan<byte> block) =>
        Fit(parameters.Hash([.. parameters.Salt, .. block]), parameters.BlockSize);

    private static byte[] Fit(byte[] value, int length)
    {
        var fitted = new byte[length];
        fitted.AsSpan().Fill(0x36);
        value.AsSpan(0, Math.Min(length, value.Length)).CopyTo(fitted);
        return fitted;
    }

    private static byte[] Cipher(Parameters parameters, byte[] key, byte[] iv, byte[] data, bool encrypt)
    {
        var padded = new byte[(data.Length + parameters.BlockSize - 1) / parameters.BlockSize * parameters.BlockSize];
        data.CopyTo(padded, 0);
        using var aes = Aes.Create();
        aes.Key = key;
        var vector = iv.AsSpan(0, parameters.BlockSize);
        return encrypt ? aes.EncryptCbc(padded, vector, PaddingMode.None) : aes.DecryptCbc(padded, vector, PaddingMode.None);
    }

    private static byte[] Base64(XElement element, string name)
    {
        try
        {
            return Convert.FromBase64String((string?)element.Attribute(name) ?? throw Invalid(name));
        }
        catch (FormatException)
        {
            throw Invalid(name);
        }
    }

    private static InvalidDataException Invalid(string what) => new($"Invalid agile encryption descriptor: {what}.");

    private sealed record Parameters(int SaltSize, int BlockSize, int KeyBytes, HashAlgorithmName HashName, int HashSize, byte[] Salt)
    {
        public byte[] Hash(ReadOnlySpan<byte> data) => CryptographicOperations.HashData(HashName, data);

        public static Parameters From(XElement element)
        {
            if ((string?)element.Attribute("cipherAlgorithm") != "AES" || (string?)element.Attribute("cipherChaining") != "ChainingModeCBC")
                throw new NotSupportedException("Only AES-CBC agile encryption is supported.");
            var hash = (string?)element.Attribute("hashAlgorithm") switch
            {
                "SHA1" => HashAlgorithmName.SHA1,
                "SHA256" => HashAlgorithmName.SHA256,
                "SHA384" => HashAlgorithmName.SHA384,
                "SHA512" => HashAlgorithmName.SHA512,
                _ => throw new NotSupportedException("Unsupported agile hash algorithm."),
            };
            var keyBits = (int?)element.Attribute("keyBits") ?? 0;
            var blockSize = (int?)element.Attribute("blockSize") ?? 0;
            var hashSize = (int?)element.Attribute("hashSize") ?? 0;
            var salt = Base64(element, "saltValue");
            if (keyBits is not (128 or 192 or 256) || blockSize != 16 || hashSize is < 20 or > 64 || salt.Length is < 1 or > 65536)
                throw Invalid("key parameters");
            return new Parameters(salt.Length, blockSize, keyBits / 8, hash, hashSize, salt);
        }

        public IEnumerable<XAttribute> Attributes() =>
        [
            new("saltSize", SaltSize), new("blockSize", BlockSize), new("keyBits", KeyBytes * 8), new("hashSize", HashSize),
            new("cipherAlgorithm", "AES"), new("cipherChaining", "ChainingModeCBC"), new("hashAlgorithm", HashName.Name!),
            new("saltValue", Convert.ToBase64String(Salt)),
        ];
    }
}

internal sealed record OoxmlDecryption(OdfDecryptionStatus Status, byte[]? Package);
