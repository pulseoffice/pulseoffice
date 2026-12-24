using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using PulseOffice.Formats.Interchange.Text.Plain;

namespace PulseOffice.Shell;

public interface IOwnerFileFormat
{
    byte[] Write(string user, OwnerFileLayout layout);

    string? Read(ReadOnlySpan<byte> content, OwnerFileLayout layout);
}

public sealed class OwnerFileFormat(ICodePages codePages) : IOwnerFileFormat
{
    public const int LongestName = 52;
    public const int ReadLimit = 256;

    private const int WordLength = 162;
    private const int OfficeLength = 165;
    private const int WordNameAt = 54;
    private const int OfficeNameAt = 55;
    private const int WesternCodePage = 1252;

    public byte[] Write(string user, OwnerFileLayout layout)
    {
        ArgumentException.ThrowIfNullOrEmpty(user);

        var name = Shortened(user);
        var word = layout == OwnerFileLayout.Word;
        var content = new byte[word ? WordLength : OfficeLength];
        var wideAt = word ? WordNameAt : OfficeNameAt;
        if (!word)
        {
            content.AsSpan(1, OfficeNameAt - 1).Fill((byte)' ');
            for (var at = OfficeNameAt + 2; at < content.Length; at += 2) content[at] = (byte)' ';
        }

        content[0] = (byte)name.Length;
        Narrow(name).CopyTo(content.AsSpan(1));
        if (layout == OwnerFileLayout.PowerPoint) content[1 + name.Length] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(content.AsSpan(wideAt), (ushort)name.Length);
        Encoding.Unicode.GetBytes(name, content.AsSpan(wideAt + 2));
        return content;
    }

    public string? Read(ReadOnlySpan<byte> content, OwnerFileLayout layout)
    {
        var (first, second) = layout == OwnerFileLayout.Word ? (WordNameAt, OfficeNameAt) : (OfficeNameAt, WordNameAt);
        return WideName(content, first) ?? WideName(content, second) ?? NarrowName(content);
    }

    private static string Shortened(string user)
    {
        var name = user.Length <= LongestName ? user : user[..LongestName];
        return char.IsHighSurrogate(name[^1]) ? name[..^1] : name;
    }

    private byte[] Narrow(string name)
    {
        var codePage = CultureInfo.InstalledUICulture.TextInfo.ANSICodePage;
        if (name.All(char.IsAscii)) return Encoding.ASCII.GetBytes(name);
        if (codePage == WesternCodePage && name.All(character => char.IsAscii(character) || character is >= '\u00A0' and <= '\u00FF'))
            return Encoding.Latin1.GetBytes(name);

        var encoding = codePages.Get(codePage);
        return [.. name.Select(character => encoding.GetBytes([character]) is [var single] ? single : (byte)'?')];
    }

    private static string? WideName(ReadOnlySpan<byte> content, int at)
    {
        if (content.Length < at + 2) return null;
        var length = BinaryPrimitives.ReadUInt16LittleEndian(content[at..]);
        return length is 0 or > LongestName || content.Length < at + 2 + 2 * length
            ? null
            : Readable(Encoding.Unicode.GetString(content.Slice(at + 2, 2 * length)));
    }

    private static string? NarrowName(ReadOnlySpan<byte> content) =>
        content.Length > 1 && content[0] is > 0 and <= LongestName && content.Length > content[0]
            ? Readable(Encoding.Latin1.GetString(content.Slice(1, content[0])))
            : null;

    private static string? Readable(string name) =>
        string.Concat(name.Where(character => !char.IsControl(character))).Trim() is { Length: > 0 } text ? text : null;
}
