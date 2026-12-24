using System.Xml.Linq;
using PulseOffice.Formats.Packaging;

namespace PulseOffice.Formats.Odf;

internal sealed record OdpGroupShape(string Key, string? Name, IReadOnlyList<string> Children, double RotationDegrees = 0)
{
    public PulseOffice.Drawing.Shapes.ShapeStyle? Effects { get; init; }
}

internal sealed class OdpGroupMembers(IReadOnlyDictionary<string, IReadOnlyList<string>> members, IReadOnlyList<OdpGroupShape> shapes)
{
    public IReadOnlyList<OdpGroupShape> Shapes => shapes;

    public IReadOnlyList<string> Of(string group) => members.GetValueOrDefault(group) ?? [];
}

internal sealed class OdpGroupFlattener
{
    private const int MaximumDepth = 64;

    private readonly XName _group = OdfPackage.Namespaces.Draw + "g";
    private readonly OdpElementVisibility _visibility = new();
    private readonly XName _name = OdfPackage.Namespaces.Draw + "name";
    private readonly XName _xmlId = OdfPackage.Namespaces.Xml + "id";
    private readonly XName _drawId = OdfPackage.Namespaces.Draw + "id";
    private readonly OdpGroupEffects _effects = new();
    private readonly XName _rotation = XNamespace.Get("urn:pulseoffice:presentation-group") + "rotation";

    public XElement Flatten(XElement page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var members = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var shapes = new List<OdpGroupShape>();
        var anonymous = 0;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var shapeIds = page.Elements().Where(element => element.Name != _group).Select(IdOf).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var group in page.Elements(_group).ToList()) Collect(group, members, shapes, keys, shapeIds, ref anonymous, 0);

        while (page.Elements(_group).FirstOrDefault() is { } group)
        {
            var children = group.Nodes().ToList();
            var hidden = _visibility.Hidden(group);
            foreach (var child in children)
            {
                child.Remove();
                if (hidden && child is XElement element) _visibility.Inherit(element);
            }
            group.ReplaceWith(children);
        }

        page.AddAnnotation(new OdpGroupMembers(members, shapes));
        return page;
    }

    private (string Key, List<string> Leaves) Collect(XElement group, Dictionary<string, IReadOnlyList<string>> members, List<OdpGroupShape> shapes, HashSet<string> keys, HashSet<string> shapeIds, ref int anonymous, int depth)
    {
        var leaves = new List<string>();
        var direct = new List<string>();
        var groupId = IdOf(group) is { } declared && keys.Add(declared) ? declared : null;
        var key = groupId ?? Anonymous(keys, ref anonymous);
        var index = 0;
        foreach (var child in group.Elements())
        {
            index++;
            if (child.Name == _group && depth >= MaximumDepth) continue;
            if (child.Name == _group)
            {
                var nested = Collect(child, members, shapes, keys, shapeIds, ref anonymous, depth + 1);
                leaves.AddRange(nested.Leaves);
                direct.Add(nested.Key);
                continue;
            }
            if (IdOf(child) is not { } id || !shapeIds.Add(id))
            {
                id = $"{key}.{index}";
                child.SetAttributeValue(_xmlId, null);
                child.SetAttributeValue(_drawId, id);
                shapeIds.Add(id);
            }
            leaves.Add(id);
            direct.Add(id);
        }
        if (groupId is not null) members[groupId] = leaves;
        var rotation = double.TryParse((string?)group.Attribute(_rotation), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var degrees) && double.IsFinite(degrees) ? degrees : 0;
        shapes.Add(new OdpGroupShape(key, (string?)group.Attribute(_name), direct, rotation) { Effects = _effects.Read(group) });
        return (key, leaves);
    }

    private string Anonymous(HashSet<string> keys, ref int anonymous)
    {
        string key;
        do key = $"pulseoffice-group-{++anonymous}";
        while (!keys.Add(key));
        return key;
    }

    private string? IdOf(XElement element) => (string?)element.Attribute(_xmlId) ?? (string?)element.Attribute(_drawId);
}
