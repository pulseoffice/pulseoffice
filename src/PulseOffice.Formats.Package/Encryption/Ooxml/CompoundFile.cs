namespace PulseOffice.Formats.Packaging.Encryption.Ooxml;

public sealed record CompoundNode(string Name, byte[]? Content, IReadOnlyList<CompoundNode> Children)
{
    public bool IsStream => Content is not null;

    public static CompoundNode Stream(string name, byte[] content) => new(name, content, []);

    public static CompoundNode Storage(string name, params IReadOnlyList<CompoundNode> children) => new(name, null, children);

    public CompoundNode? Find(string name) =>
        Children.FirstOrDefault(child => string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase));
}

public interface ICompoundFile
{
    bool IsCompoundFile(Stream stream);

    CompoundNode Read(Stream stream);

    void Write(CompoundNode root, Stream destination);
}

public sealed class CompoundFile : ICompoundFile
{
    internal static ReadOnlySpan<byte> Signature => [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    private const long MaxFileBytes = 1L << 30;

    private readonly CompoundFileReader _reader = new();
    private readonly CompoundFileWriter _writer = new();

    public bool IsCompoundFile(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek) return false;
        var origin = stream.Position;
        try
        {
            stream.Position = 0;
            Span<byte> head = stackalloc byte[8];
            return stream.ReadAtLeast(head, 8, throwOnEndOfStream: false) == 8 && head.SequenceEqual(Signature);
        }
        finally
        {
            stream.Position = origin;
        }
    }

    public CompoundNode Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (stream.CanSeek && stream.Length > MaxFileBytes) throw new InvalidDataException("Compound file too large.");
        using var buffer = new MemoryStream();
        if (stream.CanSeek) stream.Position = 0;
        new BoundedReadStream(stream, MaxFileBytes).CopyTo(buffer);
        return _reader.Read(buffer.GetBuffer().AsSpan(0, (int)buffer.Length).ToArray());
    }

    public void Write(CompoundNode root, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(destination);
        _writer.Write(root, destination);
    }
}
