using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Documents;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed class OdtStyleSink(string prefix) : OdtXml
{
    private readonly Dictionary<string, string> _known = new(StringComparer.Ordinal);
    private int _counter;

    public List<XElement> Styles { get; } = [];

    public string Register(string family, string? parent, IEnumerable<object?> content, string? namePrefix = null)
    {
        var body = new XElement(Style + "style",
            new XAttribute(Style + "family", family),
            parent is null ? null : new XAttribute(Style + "parent-style-name", parent),
            content);
        var key = body.ToString(SaveOptions.DisableFormatting);
        if (_known.TryGetValue(key, out var existing)) return existing;

        var name = prefix + (namePrefix ?? family[..1].ToUpperInvariant()) + (++_counter).ToString(CultureInfo.InvariantCulture);
        body.ReplaceAttributes(new object[] { new XAttribute(Style + "name", name) }.Concat(body.Attributes().ToList()));
        Styles.Add(body);
        _known[key] = name;
        return name;
    }

    public void Add(XElement style) => Styles.Add(style);
}

internal sealed record OdtMediaEntry(string Path, byte[] Data, string MediaType);

internal sealed class OdtWriteSession(TextDocument document)
{
    private IReadOnlyDictionary<string, string>? _citations;
    private readonly Dictionary<string, string> _indexIds = new(StringComparer.Ordinal);
    private int _index;

    public TextDocument Document { get; } = document;

    public IReadOnlyDictionary<string, string> PageColumnSections { get; init; } = new Dictionary<string, string>();

    public Dictionary<PulseOffice.Documents.Blocks.CellNumberFormat, string> DataStyles { get; } = [];

    public Dictionary<(string Picture, bool Time), string?> FieldDataStyles { get; } = [];

    public List<XElement> FieldDataStyleElements { get; } = [];

    private HashSet<string>? _sequenceReferences;

    public bool IsSequenceReference(string name, Func<TextDocument, IEnumerable<string>> scan)
    {
        _sequenceReferences ??= new HashSet<string>(scan(Document), StringComparer.Ordinal);
        return _sequenceReferences.Contains(name);
    }

    public string? ImpliedInitialPage { get; set; }

    public int? ImpliedLineNumberStart { get; set; }

    public OdtDrawingSession Drawing { get; } = new(new PulseOffice.Text.Rich.TextCultures(System.Globalization.CultureInfo.InvariantCulture).For(document.Language),
        id => document.Objects.Find(id) is { Content: not PulseOffice.Documents.Objects.EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ConnectorObject } } ? id : null);

    public OdtStyleSink ContentStyles { get; } = new(string.Empty);

    public OdtStyleSink HeaderStyles { get; } = new("M");

    public HashSet<string> RegionChanges { get; } = new(StringComparer.Ordinal);

    public List<OdtMediaEntry> Media { get; } = [];

    private readonly Dictionary<string, string> _sharedMedia = new(StringComparer.Ordinal);

    public HashSet<string> Fonts { get; } = new(StringComparer.OrdinalIgnoreCase);

    public OdtListContinuity Lists { get; } = new();

    public void AddMedia(string path, byte[] data, string mediaType)
    {
        if (Media.All(entry => entry.Path != path)) Media.Add(new OdtMediaEntry(path, data, mediaType));
    }

    public string SharedMedia(string path, byte[] data, string mediaType)
    {
        var key = $"{mediaType}:{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))}";
        if (_sharedMedia.TryGetValue(key, out var existing)) return existing;
        _sharedMedia[key] = path;
        AddMedia(path, data, mediaType);
        return path;
    }

    public string Citation(string noteId, Func<TextDocument, IReadOnlyDictionary<string, string>> number) =>
        (_citations ??= number(Document)).GetValueOrDefault(noteId) ?? string.Empty;

    public string IndexId(string key, bool opening)
    {
        if (opening || !_indexIds.TryGetValue(key, out var id))
        {
            id = "IMark" + (++_index).ToString(CultureInfo.InvariantCulture);
            _indexIds[key] = id;
        }
        return id;
    }
}
