using DocumentFormat.OpenXml;
using PulseOffice.Document.Embedding;

namespace PulseOffice.Formats.OpenXml;

public sealed class OoxmlObjectNameMapper
{
    private const string Uri = "{6F0B7E7C-2D44-4C1B-9E5A-5155A0E1C0DE}";
    private const string KindUri = "{6F0B7E7C-2D44-4C1B-9E5A-5155A0E1C0DF}";
    private const string Namespace = "urn:pulseoffice:object-name";
    private const string DrawingNamespace = "http://schemas.openxmlformats.org/drawingml/2006/main";

    public TElement Write<TElement>(TElement node, EmbeddedObject content) where TElement : OpenXmlElement
    {
        ArgumentNullException.ThrowIfNull(content);
        if (node.Descendants().FirstOrDefault(element => element.LocalName == "cNvPr") is not OpenXmlElement properties) return node;
        var visible = Attribute(properties, "name");
        var marker = visible is not null && _marker.IsMatch(visible) ? visible : null;
        if (marker is null && content.Name is not { Length: > 0 }) return node;

        var extensions = new OpenXmlUnknownElement("a", "extLst", DrawingNamespace);
        if (marker is not null) extensions.AppendChild(Extension(KindUri, "kind", marker));
        if (content.Name is { Length: > 0 } name) extensions.AppendChild(Extension(Uri, "name", name));
        properties.AppendChild(extensions);
        properties.SetAttribute(new OpenXmlAttribute("name", string.Empty, content.Name is { Length: > 0 } chosen ? chosen : Readable(marker!, Attribute(properties, "id"))));
        return node;
    }

    public string? Marker(OpenXmlElement node)
    {
        var kind = node.Descendants()
            .FirstOrDefault(element => element.LocalName == "kind" && element.NamespaceUri == Namespace)?
            .GetAttributes().FirstOrDefault(attribute => attribute.LocalName == "val").Value;
        if (kind is { Length: > 0 }) return kind;
        var properties = node.LocalName == "cNvPr" ? node : node.Descendants().FirstOrDefault(element => element.LocalName == "cNvPr");
        return properties is null ? null : Attribute(properties, "name");
    }

    private string Readable(string marker, string? id) => $"{marker["Deck".Length..]} {id}".Trim();

    private OpenXmlUnknownElement Extension(string uri, string name, string value)
    {
        var extension = new OpenXmlUnknownElement("a", "ext", DrawingNamespace);
        extension.SetAttribute(new OpenXmlAttribute("uri", string.Empty, uri));
        var element = new OpenXmlUnknownElement("qo", name, Namespace);
        element.SetAttribute(new OpenXmlAttribute("val", string.Empty, value));
        extension.AppendChild(element);
        return extension;
    }

    private string? Attribute(OpenXmlElement element, string name) =>
        element.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == name && string.IsNullOrEmpty(attribute.NamespaceUri)).Value is { Length: > 0 } value ? value : null;

    private readonly System.Text.RegularExpressions.Regex _marker = new(@"^Deck[A-Z]\w*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public EmbeddedObject Read(EmbeddedObject content, OpenXmlElement node) =>
        NameOf(node) is { } name ? content with { Name = name } : content;

    public string? NameOf(OpenXmlElement node)
    {
        var value = node.Descendants()
            .FirstOrDefault(element => element.LocalName == "name" && element.NamespaceUri == Namespace)?
            .GetAttributes().FirstOrDefault(attribute => attribute.LocalName == "val").Value;
        if (value is { Length: > 0 }) return value;

        var visible = node.Descendants().FirstOrDefault(element => element.LocalName == "cNvPr")?
            .GetAttributes().FirstOrDefault(attribute => attribute.LocalName == "name").Value;
        return visible is { Length: > 0 } && !_generated.IsMatch(visible) ? visible : null;
    }

    private readonly System.Text.RegularExpressions.Regex _generated = new(
        @"^(Deck\w*|PlaceHolder|Shape|CustomShape|Custom Shape|Picture|Image|Freeform|Group|Line|Connector|Straight Connector|TextBox|Text Box|TextShape|Rectangle|Oval|Title|Content Placeholder|Media|Table|Object|Chart|Graphic|Formula|Fontwork|Control|\w+\s?\d+#\d+)(\s*\d+)?$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
}
