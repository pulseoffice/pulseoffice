using DocumentFormat.OpenXml;

namespace PulseOffice.Formats.OpenXml;

internal sealed class AutomaticInkMarker
{
    private const string Uri = "{6F0B7E7C-2D44-4C1B-9E5A-5155A0E1C0E0}";
    private const string Namespace = "urn:pulseoffice:automatic-ink";
    private const string DrawingNamespace = "http://schemas.openxmlformats.org/drawingml/2006/main";

    public OpenXmlElement Marker()
    {
        var extensions = new OpenXmlUnknownElement("a", "extLst", DrawingNamespace);
        var extension = new OpenXmlUnknownElement("a", "ext", DrawingNamespace);
        extension.SetAttribute(new OpenXmlAttribute("uri", string.Empty, Uri));
        extension.AppendChild(new OpenXmlUnknownElement("qo", "automaticInk", Namespace));
        extensions.AppendChild(extension);
        return extensions;
    }

    public bool Carries(OpenXmlElement? run) =>
        run?.Descendants().Any(element => element.LocalName == "automaticInk" && element.NamespaceUri == Namespace) == true;
}
