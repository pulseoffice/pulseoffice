using PulseOffice.Document.Embedding;
using PulseOffice.Drawing;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Sheets;
using A = DocumentFormat.OpenXml.Drawing;
using Xdr = DocumentFormat.OpenXml.Drawing.Spreadsheet;

namespace PulseOffice.Formats.OpenXml;

internal sealed record GluedSites(uint? Start, uint? End);

internal sealed class SheetConnectorGlue(OoxmlConnectionSites sites, OoxmlConnectorSides sides, OoxmlAutomaticGlue automatic)
{
    public SheetConnectorGlue() : this(new OoxmlConnectionSites(), new OoxmlConnectorSides(), new OoxmlAutomaticGlue())
    {
    }

    public void Write(Xdr.WorksheetDrawing drawing, IReadOnlyList<PlacedObject> objects)
    {
        Separate(drawing);
        var shapes = drawing.Descendants<Xdr.ConnectionShape>().ToList();
        if (shapes.Count == 0) return;
        var ids = drawing.Descendants<Xdr.NonVisualDrawingProperties>()
            .Where(properties => properties.Name?.Value is not null && properties.Id?.Value is not null)
            .GroupBy(properties => properties.Name!.Value!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Id!.Value, StringComparer.Ordinal);
        var members = Members(objects);
        foreach (var shape in shapes)
        {
            if (shape.NonVisualConnectionShapeProperties is not { NonVisualDrawingProperties.Name.Value: { } name, NonVisualConnectorShapeDrawingProperties: { } visual }
                || !members.TryGetValue(name, out var item) || item.Content is not ConnectorObject connector) continue;
            var (start, end) = sides.Of(connector, item.Width, item.Height);
            uint? Target(ConnectorEndpoint endpoint) => endpoint.ObjectId is { Length: > 0 } target && target != name && ids.TryGetValue(target, out var id) ? id : null;
            uint Index(ConnectorEndpoint endpoint, ConnectorSite side) => members.TryGetValue(endpoint.ObjectId!, out var target)
                ? sites.Index(target.Content, target.Width, target.Height, side)
                : sites.Index(side);
            var source = Target(connector.Start);
            var destination = Target(connector.End);
            if (source is { } from) visual.AppendChild(new A.StartConnection { Id = from, Index = Index(connector.Start, start) });
            if (destination is { } to) visual.AppendChild(new A.EndConnection { Id = to, Index = Index(connector.End, end) });
            automatic.Write(visual, connector, source is not null, destination is not null);
        }
    }

    public IReadOnlyList<PlacedObject> Read(IReadOnlyList<PlacedObject> objects, IReadOnlyDictionary<string, GluedSites> glued)
    {
        if (glued.Count == 0) return objects;
        var members = Members(objects);
        return [.. objects.Select(item => item with { Content = Settled(item.Content, glued, members) })];
    }

    private EmbeddedObject Settled(EmbeddedObject content, IReadOnlyDictionary<string, GluedSites> glued, Dictionary<string, Member> members) => content switch
    {
        ConnectorObject connector when glued.TryGetValue(connector.Id, out var indexes) => connector with
        {
            Start = Settled(connector.Start, indexes.Start, members),
            End = Settled(connector.End, indexes.End, members),
        },
        ShapeGroupObject group => group with { Children = [.. group.Children.Select(child => child with { Content = Settled(child.Content, glued, members) })] },
        _ => content,
    };

    private ConnectorEndpoint Settled(ConnectorEndpoint endpoint, uint? index, Dictionary<string, Member> members) =>
        index is { } site && endpoint.ObjectId is { Length: > 0 } id && members.TryGetValue(id, out var target)
            ? endpoint with { Site = sites.Site(target.Content, target.Width, target.Height, site) }
            : endpoint;

    private sealed record Member(EmbeddedObject Content, double Width, double Height);

    private Dictionary<string, Member> Members(IEnumerable<PlacedObject> objects)
    {
        var members = new Dictionary<string, Member>(StringComparer.Ordinal);
        foreach (var item in objects) Collect(members, item.Id, new Member(item.Content, item.Size.Width.Value, item.Size.Height.Value));
        return members;
    }

    private void Collect(Dictionary<string, Member> members, string id, Member member)
    {
        members.TryAdd(id, member);
        if (member.Content is not ShapeGroupObject group) return;
        foreach (var child in group.Children)
        {
            var (_, _, width, height) = child.Scaled(member.Width, member.Height);
            Collect(members, child.Content.Id, new Member(child.Content, width, height));
        }
    }

    private void Separate(Xdr.WorksheetDrawing drawing)
    {
        var all = drawing.Descendants<Xdr.NonVisualDrawingProperties>().Where(properties => properties.Id?.Value is not null).ToList();
        var last = all.Count == 0 ? 0U : all.Max(properties => properties.Id!.Value);
        var owners = new Dictionary<uint, string?>();
        foreach (var properties in all)
        {
            if (owners.TryAdd(properties.Id!.Value, properties.Name?.Value) || owners[properties.Id.Value] == properties.Name?.Value) continue;
            properties.Id = ++last;
            owners[last] = properties.Name?.Value;
        }
    }
}
