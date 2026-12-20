using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace PulseOffice.Formats.Packaging.Encryption.Ooxml;

public interface IOoxmlPackageEncryption
{
    bool IsEncrypted(Stream stream);

    bool IsOfficeOpenXml(Stream package);

    OdfDecryptionResult Decrypt(Stream stream, string password);

    MemoryStream Encrypt(Stream package, string password);
}

public sealed class OoxmlPackageEncryption(ICompoundFile compoundFile) : IOoxmlPackageEncryption
{
    private const string InfoStream = "EncryptionInfo";
    private const string PackageStream = "EncryptedPackage";

    private readonly AgileEncryption _agile = new(new XmlPartLoader());
    private readonly StandardEncryption _standard = new();

    public bool IsEncrypted(Stream stream)
    {
        if (!compoundFile.IsCompoundFile(stream)) return false;
        var origin = stream.Position;
        try
        {
            var root = compoundFile.Read(stream);
            return root.Find(InfoStream) is { IsStream: true } && root.Find(PackageStream) is { IsStream: true };
        }
        catch (InvalidDataException)
        {
            return false;
        }
        finally
        {
            stream.Position = origin;
        }
    }

    public bool IsOfficeOpenXml(Stream package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!package.CanSeek) return false;
        var origin = package.Position;
        try
        {
            package.Position = 0;
            using var archive = new ZipArchive(package, ZipArchiveMode.Read, leaveOpen: true);
            return archive.GetEntry("[Content_Types].xml") is not null;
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

    public OdfDecryptionResult Decrypt(Stream stream, string password)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(password);
        var root = compoundFile.Read(stream);
        if (root.Find(InfoStream)?.Content is not { } info || root.Find(PackageStream)?.Content is not { } package)
            return new OdfDecryptionResult(OdfDecryptionStatus.Unsupported, null);
        if (info.Length < 8) throw new InvalidDataException("EncryptionInfo too short.");

        var major = BinaryPrimitives.ReadUInt16LittleEndian(info);
        var minor = BinaryPrimitives.ReadUInt16LittleEndian(info.AsSpan(2));
        OoxmlDecryption result;
        try
        {
            result = (major, minor) switch
            {
                (4, 4) => _agile.Decrypt(info.AsSpan(8), package, password),
                (2 or 3 or 4, 2) => _standard.Decrypt(info.AsSpan(4), package, password),
                _ => new OoxmlDecryption(OdfDecryptionStatus.Unsupported, null),
            };
        }
        catch (Exception ex) when (ex is NotSupportedException or CryptographicException)
        {
            return new OdfDecryptionResult(OdfDecryptionStatus.Unsupported, null);
        }

        return result.Package is { } plain
            ? new OdfDecryptionResult(result.Status, new MemoryStream(plain), new PasswordProtection(password))
            : new OdfDecryptionResult(result.Status, null);
    }

    public MemoryStream Encrypt(Stream package, string password)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(password);
        using var plain = new MemoryStream();
        if (package.CanSeek) package.Position = 0;
        package.CopyTo(plain);
        var (info, encrypted) = _agile.Encrypt(plain.GetBuffer().AsSpan(0, (int)plain.Length), password);

        var root = CompoundNode.Storage("Root Entry",
            CompoundNode.Storage("\u0006DataSpaces",
                CompoundNode.Stream("Version", VersionInfo()),
                CompoundNode.Stream("DataSpaceMap", DataSpaceMap()),
                CompoundNode.Storage("DataSpaceInfo", CompoundNode.Stream("StrongEncryptionDataSpace", DataSpaceDefinition())),
                CompoundNode.Storage("TransformInfo",
                    CompoundNode.Storage("StrongEncryptionTransform", CompoundNode.Stream("\u0006Primary", TransformInfo())))),
            CompoundNode.Stream(InfoStream, info),
            CompoundNode.Stream(PackageStream, encrypted));
        var output = new MemoryStream();
        compoundFile.Write(root, output);
        output.Position = 0;
        return output;
    }

    private static byte[] VersionInfo()
    {
        using var data = new Writer();
        data.String("Microsoft.Container.DataSpaces");
        data.Versions(3);
        return data.ToArray();
    }

    private static byte[] DataSpaceMap()
    {
        using var entry = new Writer();
        entry.U32(1);
        entry.U32(0);
        entry.String(PackageStream);
        entry.String("StrongEncryptionDataSpace");
        var body = entry.ToArray();

        using var data = new Writer();
        data.U32(8);
        data.U32(1);
        data.U32((uint)(body.Length + 4));
        data.Bytes(body);
        return data.ToArray();
    }

    private static byte[] DataSpaceDefinition()
    {
        using var data = new Writer();
        data.U32(8);
        data.U32(1);
        data.String("StrongEncryptionTransform");
        return data.ToArray();
    }

    private static byte[] TransformInfo()
    {
        const string id = "{FF9A3F03-56EF-4613-BDD5-5A41C1D07246}";
        using var data = new Writer();
        data.U32((uint)(8 + 4 + id.Length * 2));
        data.U32(1);
        data.String(id);
        data.String("Microsoft.Container.EncryptionTransform");
        data.Versions(3);
        data.U32(0);
        data.U32(0);
        data.U32(0);
        data.U32(4);
        return data.ToArray();
    }

    private sealed class Writer : IDisposable
    {
        private readonly MemoryStream _buffer = new();

        public void U32(uint value)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            _buffer.Write(bytes);
        }

        public void Bytes(ReadOnlySpan<byte> bytes) => _buffer.Write(bytes);

        public void String(string value)
        {
            var bytes = Encoding.Unicode.GetBytes(value);
            U32((uint)bytes.Length);
            _buffer.Write(bytes);
            var padding = (4 - bytes.Length % 4) % 4;
            for (var i = 0; i < padding; i++) _buffer.WriteByte(0);
        }

        public void Versions(int count)
        {
            for (var i = 0; i < count; i++) U32(1);
        }

        public byte[] ToArray() => _buffer.ToArray();

        public void Dispose() => _buffer.Dispose();
    }
}
