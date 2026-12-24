using System.Buffers.Binary;
using System.Text;
using PulseOffice.Document.Embedding;
using PulseOffice.Formats.Packaging.Encryption.Ooxml;

namespace PulseOffice.Formats.OpenXml.Embedding;

public sealed record OoxmlOleWrite(string ProgId, string? PackageContentType, byte[] Data);

public sealed record OoxmlOleRead(string MediaType, string? FileName, byte[] Data);

public sealed class OoxmlOleIdentity(ICompoundFile compound)
{
    public OoxmlOleIdentity()
        : this(new CompoundFile())
    {
    }

    public const string PackageProgId = "Package";

    private const string NativeStream = "\u0001Ole10Native";
    private const string CompObjStream = "\u0001CompObj";
    private const int LargestName = 1024;

    private static readonly byte[] PackageClassId = [0x0C, 0x00, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0xC0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46];

    private readonly IReadOnlyDictionary<string, string> _progIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = "Excel.Sheet.12",
        ["application/vnd.ms-excel.sheet.macroEnabled.12"] = "Excel.SheetMacroEnabled.12",
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = "Word.Document.12",
        ["application/vnd.ms-word.document.macroEnabled.12"] = "Word.DocumentMacroEnabled.12",
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = "PowerPoint.Show.12",
    };

    private readonly IReadOnlyDictionary<string, string> _extensions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".ods"] = "application/vnd.oasis.opendocument.spreadsheet",
        [".odt"] = "application/vnd.oasis.opendocument.text",
        [".odp"] = "application/vnd.oasis.opendocument.presentation",
        [".odg"] = "application/vnd.oasis.opendocument.graphics",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".pdf"] = "application/pdf",
        [".csv"] = "text/csv",
        [".txt"] = "text/plain",
    };

    private readonly OoxmlEmbeddedPackageTypes _packages = new();

    private readonly PulseOffice.Formats.MediaTypes _media = new();

    public OoxmlOleWrite Written(PackagedObject package)
    {
        ArgumentNullException.ThrowIfNull(package);
        var data = package.Data.ToArray();
        var progId = _progIds.GetValueOrDefault(package.MediaType) ?? package.MediaType;
        if (IsZip(data) && _packages.ContentType(package with { MediaType = progId }) is { } packageType && !packageType.EndsWith(".package", StringComparison.Ordinal))
            return new OoxmlOleWrite(progId, packageType, data);
        if (!package.MediaType.Contains('/', StringComparison.Ordinal) && package.MediaType.Length > 0 && !IsZip(data))
            return new OoxmlOleWrite(package.MediaType, null, data);
        return new OoxmlOleWrite(PackageProgId, null, Wrapped(package.FileName, data));
    }

    public OoxmlOleRead Read(string? progId, byte[] data, string? name)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (string.Equals(progId, PackageProgId, StringComparison.OrdinalIgnoreCase) && Unwrapped(data) is { } native)
            return new OoxmlOleRead(_extensions.GetValueOrDefault(Path.GetExtension(native.Name)) ?? _media.FromExtension(native.Name) ?? "application/octet-stream", native.Name, native.Data);
        return new OoxmlOleRead(progId is { Length: > 0 } known ? known : "application/octet-stream", name, data);
    }

    private bool IsZip(byte[] data) => data.Length > 1 && data[0] == (byte)'P' && data[1] == (byte)'K';

    private byte[] Wrapped(string fileName, byte[] data)
    {
        var name = Path.GetFileName(fileName) is { Length: > 0 } plain ? plain : "object.bin";
        var ansi = Encoding.Latin1;
        using var body = new MemoryStream();
        using (var writer = new BinaryWriter(body, ansi, leaveOpen: true))
        {
            writer.Write((ushort)2);
            Terminated(writer, ansi.GetBytes(name));
            Terminated(writer, ansi.GetBytes(name));
            writer.Write((ushort)0);
            writer.Write((ushort)3);
            writer.Write((uint)(ansi.GetByteCount(name) + 1));
            Terminated(writer, ansi.GetBytes(name));
            writer.Write((uint)data.Length);
            writer.Write(data);
            foreach (var text in new[] { name, name, name })
            {
                writer.Write((uint)text.Length);
                writer.Write(Encoding.Unicode.GetBytes(text));
            }
        }
        var native = new byte[4 + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(native, (uint)body.Length);
        body.ToArray().CopyTo(native, 4);
        using var output = new MemoryStream();
        compound.Write(CompoundNode.Storage("Root Entry", CompoundNode.Stream(CompObjStream, CompObj()), CompoundNode.Stream(NativeStream, native)), output);
        return output.ToArray();
    }

    private byte[] CompObj()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.Latin1);
        writer.Write(0xFFFE0001u);
        writer.Write(0x00000A03u);
        writer.Write(0xFFFFFFFFu);
        writer.Write(PackageClassId);
        Prefixed(writer, "OLE Package");
        writer.Write(0u);
        Prefixed(writer, PackageProgId);
        writer.Write(0x71B239F4u);
        writer.Write(0u);
        writer.Write(0u);
        writer.Write(0u);
        writer.Flush();
        return stream.ToArray();
    }

    private void Prefixed(BinaryWriter writer, string text)
    {
        writer.Write((uint)(text.Length + 1));
        writer.Write(Encoding.Latin1.GetBytes(text));
        writer.Write((byte)0);
    }

    private void Terminated(BinaryWriter writer, byte[] text)
    {
        writer.Write(text);
        writer.Write((byte)0);
    }

    private (string Name, byte[] Data)? Unwrapped(byte[] data)
    {
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            if (!compound.IsCompoundFile(stream)) return null;
            if (compound.Read(stream).Find(NativeStream)?.Content is not { Length: > 6 } native) return null;
            var reader = new SpanCursor(native);
            reader.UInt32();
            if (reader.UInt16() != 2) return null;
            var label = reader.Terminated();
            reader.Terminated();
            reader.UInt16();
            if (reader.UInt16() != 3) return null;
            reader.Skip((int)reader.UInt32());
            var size = reader.UInt32();
            return label.Length is > 0 and <= LargestName ? (label, reader.Bytes((int)size)) : null;
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentOutOfRangeException or IOException)
        {
            return null;
        }
    }

    private sealed class SpanCursor(byte[] data)
    {
        private int _at;

        public uint UInt32()
        {
            Need(4);
            var value = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(_at));
            _at += 4;
            return value;
        }

        public ushort UInt16()
        {
            Need(2);
            var value = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(_at));
            _at += 2;
            return value;
        }

        public string Terminated()
        {
            var end = Array.IndexOf(data, (byte)0, _at);
            if (end < 0) throw new InvalidDataException("Unterminated native package string.");
            var text = Encoding.Latin1.GetString(data, _at, end - _at);
            _at = end + 1;
            return text;
        }

        public void Skip(int count)
        {
            Need(count);
            _at += count;
        }

        public byte[] Bytes(int count)
        {
            Need(count);
            var bytes = data.AsSpan(_at, count).ToArray();
            _at += count;
            return bytes;
        }

        private void Need(int count)
        {
            if (count < 0 || _at + count > data.Length) throw new InvalidDataException("Truncated native package.");
        }
    }
}
