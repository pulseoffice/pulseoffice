using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.Packaging;

namespace PulseOffice.Formats.Odf;

internal sealed class OdpGroupEffects
{
    private readonly XNamespace _group = "urn:pulseoffice:presentation-group";
    private readonly OdfShapeStyleMapper _mapper = new();
    private readonly OdfShapeStyleReader _reader = new();
    private readonly OdfShapeVocabulary _vocabulary = new();

    private IReadOnlyList<(string Prefix, XNamespace Namespace)> Namespaces =>
    [
        ("draw", OdfPackage.Namespaces.Draw), ("loext", OdfPackage.Namespaces.Loext), ("pulse", _vocabulary.PulseShape),
    ];

    public void Write(XElement group, ShapeStyle effects)
    {
        var built = _mapper.Build("group", effects).Element(OdfPackage.Namespaces.Style + "graphic-properties");
        foreach (var attribute in built?.Attributes() ?? [])
            if (Effect(attribute.Name.LocalName) && Namespaces.FirstOrDefault(pair => pair.Namespace == attribute.Name.Namespace) is { Prefix: { } prefix })
                group.SetAttributeValue(_group + $"{prefix}.{attribute.Name.LocalName}", attribute.Value);
    }

    public ShapeStyle? Read(XElement group)
    {
        var graphic = new XElement(OdfPackage.Namespaces.Style + "graphic-properties");
        foreach (var attribute in group.Attributes().Where(attribute => attribute.Name.Namespace == _group && attribute.Name.LocalName.Contains('.', StringComparison.Ordinal)))
        {
            var parts = attribute.Name.LocalName.Split('.', 2);
            if (Namespaces.FirstOrDefault(pair => pair.Prefix == parts[0]) is { Namespace: { } space }) graphic.SetAttributeValue(space + parts[1], attribute.Value);
        }
        if (!graphic.HasAttributes) return null;
        var style = new XElement(OdfPackage.Namespaces.Style + "style", graphic);
        return _reader.Read(style, new Dictionary<string, XElement>()) with { Fill = ShapeFill.None, Line = ShapeLine.None, Text = ShapeTextStyle.Default };
    }

    private bool Effect(string name) =>
        name.Contains("shadow", StringComparison.Ordinal) || name.StartsWith("glow", StringComparison.Ordinal) || name.StartsWith("softedge", StringComparison.Ordinal)
        || name.StartsWith("reflection", StringComparison.Ordinal) || name.StartsWith("bevel", StringComparison.Ordinal);
}
