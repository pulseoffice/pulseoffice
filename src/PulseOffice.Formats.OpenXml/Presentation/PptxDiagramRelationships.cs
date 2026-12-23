using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;

namespace PulseOffice.Formats.OpenXml;

internal sealed class PptxDiagramRelationships
{
    private const string HyperlinkType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public IReadOnlyList<NativeDiagramRelationship> Read(OpenXmlPart part) =>
    [
        .. part.HyperlinkRelationships.Select(link => new NativeDiagramRelationship(link.Id, HyperlinkType, link.Uri.OriginalString, link.IsExternal)),
        .. part.ExternalRelationships.Select(external => new NativeDiagramRelationship(external.Id, external.RelationshipType, external.Uri.OriginalString, true)),
        .. part.Parts.Where(pair => pair.OpenXmlPart is ImagePart).Select(pair => new NativeDiagramRelationship(pair.RelationshipId, pair.OpenXmlPart.RelationshipType, pair.OpenXmlPart.Uri.OriginalString, false)
        {
            ContentType = pair.OpenXmlPart.ContentType,
            Data = Bytes(pair.OpenXmlPart),
        }),
    ];

    public void Write(OpenXmlPart part, IReadOnlyList<NativeDiagramRelationship> relationships)
    {
        foreach (var relationship in relationships)
        {
            if (relationship is { Data: { } data, ContentType: { } contentType })
            {
                var image = part.AddNewPart<ImagePart>(contentType, relationship.Id);
                using var stream = image.GetStream(FileMode.Create);
                stream.Write(data);
            }
            else if (!Uri.TryCreate(relationship.Target, UriKind.RelativeOrAbsolute, out var uri)) continue;
            else if (relationship.Type == HyperlinkType) part.AddHyperlinkRelationship(uri, relationship.External, relationship.Id);
            else if (relationship.External) part.AddExternalRelationship(relationship.Type, uri, relationship.Id);
        }
    }

    public bool Prune(XDocument document, IReadOnlyCollection<string> carried)
    {
        var dangling = References(document.Root).Where(attribute => !carried.Contains(attribute.Value)).ToList();
        foreach (var attribute in dangling) attribute.Remove();
        return dangling.Count > 0;
    }

    public void Rebind(XElement shape, OpenXmlPart source, SlidePart slide)
    {
        var bound = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var attribute in References(shape).ToList())
        {
            if (!bound.TryGetValue(attribute.Value, out var id)) bound[attribute.Value] = id = Bound(attribute.Value, source, slide);
            if (id is null) attribute.Remove();
            else attribute.Value = id;
        }
    }

    private IEnumerable<XAttribute> References(XElement? root) =>
        root?.DescendantsAndSelf().SelectMany(element => element.Attributes()).Where(attribute => attribute.Name.Namespace == Relationships) ?? [];

    private string? Bound(string id, OpenXmlPart source, SlidePart slide)
    {
        if (source.HyperlinkRelationships.FirstOrDefault(link => link.Id == id) is { } link) return slide.AddHyperlinkRelationship(link.Uri, link.IsExternal).Id;
        if (source.ExternalRelationships.FirstOrDefault(external => external.Id == id) is { } external)
            return slide.AddExternalRelationship(external.RelationshipType, external.Uri).Id;
        return source.TryGetPartById(id, out var part) && part is ImagePart ? slide.CreateRelationshipToPart(part) : null;
    }

    private byte[] Bytes(OpenXmlPart part)
    {
        using var stream = part.GetStream();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
