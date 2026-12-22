using System.Xml;
using System.Xml.Linq;

namespace PulseOffice.Formats.Packaging;

public sealed class XmlIdentifierFilter
{
    public const string Prefix = "pulse-id-";

    private static readonly XNamespace Xml = XNamespace.Xml;
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private static readonly XNamespace Smil = "urn:oasis:names:tc:opendocument:xmlns:smil-compatible:1.0";
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

    private static readonly HashSet<XName> Identifiers =
    [
        Xml + "id", Draw + "id", Smil + "targetElement", Draw + "start-shape", Draw + "end-shape",
        Draw + "control", Text + "continue-list",
    ];

    public void Encode(XContainer container) => Rewrite(container, Encode);

    public void Decode(XContainer container) => Rewrite(container, Decode);

    public string Encode(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        if (identifier.Length > 0 && IsName(identifier) && !identifier.StartsWith(Prefix, StringComparison.Ordinal)) return identifier;
        return Prefix + XmlConvert.EncodeLocalName("x" + identifier)[1..];
    }

    public string Decode(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        if (!identifier.StartsWith(Prefix, StringComparison.Ordinal)) return identifier;
        return XmlConvert.DecodeName("x" + identifier[Prefix.Length..])[1..];
    }

    private static bool IsName(string identifier)
    {
        try
        {
            XmlConvert.VerifyNCName(identifier);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private static void Rewrite(XContainer container, Func<string, string> map)
    {
        ArgumentNullException.ThrowIfNull(container);
        var elements = container is XElement self ? self.DescendantsAndSelf() : container.Descendants();
        foreach (var element in elements)
            foreach (var attribute in element.Attributes())
                if (Identifiers.Contains(attribute.Name))
                {
                    var mapped = map(attribute.Value);
                    if (mapped != attribute.Value) attribute.Value = mapped;
                }
    }
}
