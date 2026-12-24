using System.Xml.Linq;

namespace PulseOffice.Formats.Odf;

internal sealed record EmbeddedDocumentFile(string Path, byte[] Data, string MediaType);

internal sealed record EmbeddedDocumentParts(string MediaType, XDocument Content, IReadOnlyList<EmbeddedDocumentFile> Files);

internal sealed class OdfEmbeddedDocuments
{
    private static readonly XNamespace Manifest = OdfPackage.Namespaces.Manifest;

    private const int MostFiles = 4096;

    private static readonly string[] Embeddable =
    [
        OdfPackage.MimeTypes.Spreadsheet, OdfPackage.MimeTypes.Text, OdfPackage.MimeTypes.Presentation, OdfPackage.MimeTypes.Graphics,
    ];

    public bool Embeds(PulseOffice.Document.Embedding.PackagedObject packaged) =>
        !packaged.IsLinked && Embeddable.Contains(packaged.MediaType, StringComparer.Ordinal) && !packaged.Data.IsEmpty;

    public EmbeddedDocumentParts? Unpacked(ReadOnlyMemory<byte> data)
    {
        try
        {
            using var stream = new MemoryStream(data.ToArray(), writable: false);
            using var package = OdfPackage.OpenRead(stream);
            if (package.ReadMimeType() is not { } mimeType || !Embeddable.Contains(mimeType, StringComparer.Ordinal)) return null;
            if (package.ReadXml("content.xml") is not { } content) return null;
            var files = new List<EmbeddedDocumentFile>();
            foreach (var (path, mediaType) in Entries(package.ReadXml("META-INF/manifest.xml"), string.Empty))
            {
                if (path is "content.xml" || path.EndsWith('/') || path.StartsWith("META-INF/", StringComparison.Ordinal)) continue;
                if (package.ReadBytes(path) is { } bytes) files.Add(new EmbeddedDocumentFile(path, bytes, mediaType));
            }
            return new EmbeddedDocumentParts(mimeType, content, files);
        }
        catch (Exception exception) when (exception is InvalidDataException or System.Xml.XmlException or IOException)
        {
            return null;
        }
    }

    public string? MediaTypeOf(string folder, Func<string, XDocument?> readXml) =>
        Entries(readXml("META-INF/manifest.xml"), string.Empty)
            .Where(entry => entry.Path == folder + "/")
            .Select(entry => entry.MediaType)
            .FirstOrDefault(Embeddable.Contains);

    public byte[]? Packed(string folder, string mediaType, Func<string, byte[]?> readBytes, Func<string, XDocument?> readXml)
    {
        var prefix = folder + "/";
        var entries = Entries(readXml("META-INF/manifest.xml"), prefix)
            .Where(entry => !entry.Path.EndsWith('/') && !entry.Path.StartsWith("META-INF/", StringComparison.Ordinal))
            .ToList();
        if (entries.All(entry => entry.Path != "content.xml")) return null;
        using var stream = new MemoryStream();
        using (var package = OdfPackage.Create(stream, mediaType))
        {
            var written = new List<(string, string)>();
            foreach (var (path, type) in entries)
            {
                if (readBytes(prefix + path) is not { } bytes) continue;
                package.WriteBytes(path, bytes);
                written.Add((path, type));
            }
            package.WriteManifest(mediaType, written);
        }
        return stream.ToArray();
    }

    private IEnumerable<(string Path, string MediaType)> Entries(XDocument? manifest, string prefix) =>
        manifest?.Root?.Elements(Manifest + "file-entry")
            .Select(entry => ((string?)entry.Attribute(Manifest + "full-path") ?? string.Empty, (string?)entry.Attribute(Manifest + "media-type") ?? "application/octet-stream"))
            .Where(entry => entry.Item1.Length > prefix.Length && entry.Item1.StartsWith(prefix, StringComparison.Ordinal) && !entry.Item1.Contains("..", StringComparison.Ordinal))
            .Select(entry => (entry.Item1[prefix.Length..], entry.Item2))
            .Take(MostFiles)
        ?? [];
}
