using DocumentFormat.OpenXml;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;
using D = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml.DrawingML;

internal sealed class DrawingThemeMarks
{
    private const string Space = "urn:pulseoffice:drawing-theme";

    private const string Name = "link";

    public void Mark(D.RgbColorModelHex colour, ColorRole role, IEnumerable<ColourModifier> modifiers)
    {
        var link = new ThemeColourLink(role, string.Empty) { Modifiers = [.. modifiers.Where(modifier => modifier.Name != "alpha")] };
        colour.SetAttribute(new OpenXmlAttribute("pulsetheme", Name, Space, link.Token));
    }

    public ThemeColourLink? Read(OpenXmlElement? colour, string? hex) =>
        hex is not null && colour?.ExtendedAttributes.FirstOrDefault(attribute => attribute.LocalName == Name && attribute.NamespaceUri == Space).Value is { Length: > 0 } token
            ? ThemeColourLink.Parse(token, hex) : null;
}
