using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfComplexColours
{
    private const int DrawingUnitsPerStep = 10;

    private readonly IReadOnlyList<(ColorRole Role, string Token)> _roles =
    [
        (ColorRole.Text, "dark1"), (ColorRole.Background, "light1"), (ColorRole.Text2, "dark2"), (ColorRole.Background2, "light2"),
        (ColorRole.Accent1, "accent1"), (ColorRole.Accent2, "accent2"), (ColorRole.Accent3, "accent3"), (ColorRole.Accent4, "accent4"),
        (ColorRole.Accent5, "accent5"), (ColorRole.Accent6, "accent6"), (ColorRole.Hyperlink, "hyperlink"), (ColorRole.FollowedHyperlink, "followed-hyperlink"),
    ];

    private readonly IReadOnlyList<(string Drawing, string Odf)> _changes = [("lumMod", "lummod"), ("lumOff", "lumoff"), ("tint", "tint"), ("shade", "shade")];

    public static readonly XName Fill = Namespaces.Loext + "fill-complex-color";

    public static readonly XName Text = Namespaces.Loext + "char-complex-color";

    public static readonly XName Stroke = Namespaces.Loext + "stroke-complex-color";

    public XElement? Write(XName name, ThemeColourLink? link, string hex)
    {
        if (link is null || !link.Describes(hex)) return null;
        return new XElement(name,
            new XAttribute(Namespaces.Loext + "theme-type", _roles.First(pair => pair.Role == link.Role).Token),
            new XAttribute(Namespaces.Loext + "color-type", "theme"),
            link.Modifiers.Select(modifier => (Change: _changes.FirstOrDefault(pair => pair.Drawing == modifier.Name).Odf, modifier.Value))
                .Where(entry => entry.Change is not null)
                .Select(entry => new XElement(Namespaces.Loext + "transformation",
                    new XAttribute(Namespaces.Loext + "type", entry.Change),
                    new XAttribute(Namespaces.Loext + "value", ((int)Math.Round(entry.Value / (double)DrawingUnitsPerStep)).ToString(CultureInfo.InvariantCulture)))));
    }

    public ThemeColourLink? Read(XElement? colour, string hex)
    {
        if ((string?)colour?.Attribute(Namespaces.Loext + "theme-type") is not { } type || _roles.FirstOrDefault(pair => pair.Token == type) is not { Token: not null } known) return null;
        return new ThemeColourLink(known.Role, hex)
        {
            Modifiers = [.. colour!.Elements(Namespaces.Loext + "transformation")
                .Select(change => (Name: _changes.FirstOrDefault(pair => pair.Odf == (string?)change.Attribute(Namespaces.Loext + "type")).Drawing,
                    Value: int.TryParse((string?)change.Attribute(Namespaces.Loext + "value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : (int?)null))
                .Where(change => change is { Name: not null, Value: not null })
                .Select(change => new ColourModifier(change.Name, change.Value!.Value * DrawingUnitsPerStep))],
        };
    }

    public string? Stops(IReadOnlyList<GradientStop> stops) => stops.Any(stop => stop.Theme?.Describes(stop.ColorHex) == true)
        ? string.Join(';', stops.Select(stop => stop.Theme is { } link && link.Describes(stop.ColorHex) ? link.Token : string.Empty))
        : null;

    public IReadOnlyList<GradientStop> Linked(IReadOnlyList<GradientStop> stops, string? tokens)
    {
        if (tokens?.Split(';') is not { } parts || parts.Length != stops.Count) return stops;
        return [.. stops.Select((stop, index) => stop with { Theme = ThemeColourLink.Parse(parts[index], stop.ColorHex) })];
    }
}
