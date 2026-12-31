using System.Globalization;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Drawing.Shapes.Geometry;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using D = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class OoxmlConnectionSites(IPresetGeometryEngine engine, IShapePresets presets)
{
    private readonly IPresetGeometryEngine _engine = engine;
    private readonly IShapePresets _presets = presets;

    public OoxmlConnectionSites() : this(new PresetGeometryEngine(), new ShapePresets())
    {
    }

    public uint Index(SlideElement target, ConnectorSite site, (double X, double Y) end)
    {
        var bounds = target.Bounds;
        double left = bounds.Left.Value, top = bounds.Top.Value, width = bounds.Width.Value, height = bounds.Height.Value;
        var content = Content(target);
        if (site != ConnectorSite.Automatic || Sites(content, width, height) is not { Count: > 0 } sites) return Index(content, width, height, Facing(site, end, bounds));
        return (uint)sites.Select((point, index) => (Index: index, Distance: Math.Pow(left + point.X * width - end.X, 2) + Math.Pow(top + point.Y * height - end.Y, 2)))
            .MinBy(entry => entry.Distance).Index;
    }

    public ConnectorSite Site(SlideElement target, uint index) =>
        Site(Content(target), target.Bounds.Width.Value, target.Bounds.Height.Value, index);

    public uint Index(EmbeddedObject? target, double width, double height, ConnectorSite side)
    {
        if (Sites(target, width, height) is not { Count: > 0 } sites) return Index(side);
        var (across, down) = side switch
        {
            ConnectorSite.Top => (0.5, 0.0),
            ConnectorSite.Left => (0.0, 0.5),
            ConnectorSite.Bottom => (0.5, 1.0),
            _ => (1.0, 0.5),
        };
        return (uint)sites.Select((point, index) => (Index: index, Distance: Math.Pow((point.X - across) * width, 2) + Math.Pow((point.Y - down) * height, 2)))
            .MinBy(entry => entry.Distance).Index;
    }

    public ConnectorSite Site(EmbeddedObject? target, double width, double height, uint index)
    {
        if (Sites(target, width, height) is not { Count: > 0 } sites || index >= sites.Count) return Site(index);
        foreach (var side in _sides)
            if (Index(target, width, height, side) == index) return side;
        var point = sites[(int)index];
        return Facing(ConnectorSite.Automatic, (point.X * width, point.Y * height), new DocumentRect(Twip.Zero, Twip.Zero, new Twip((int)width), new Twip((int)height)));
    }

    private readonly ConnectorSite[] _sides = [ConnectorSite.Top, ConnectorSite.Left, ConnectorSite.Bottom, ConnectorSite.Right];

    private IReadOnlyList<ShapePoint>? Sites(EmbeddedObject? target, double width, double height) =>
        Preset(target) is { } preset ? _engine.ConnectionSites(preset, width, height) : null;

    private EmbeddedObject? Content(SlideElement target) => (target as ObjectElement)?.Content;

    private PresetGeometry? Preset(EmbeddedObject? target) => target switch
    {
        ShapeObject { Computed: PresetGeometry preset } => preset,
        ShapeObject { Computed: null } shape when _presets.OoxmlName(shape.Shape) is { Length: > 0 } name && _engine.Knows(name) => new PresetGeometry(name),
        _ => null,
    };

    public uint Index(ConnectorSite site) => site switch
    {
        ConnectorSite.Top => 0U,
        ConnectorSite.Left => 1U,
        ConnectorSite.Bottom => 2U,
        _ => 3U,
    };

    public ConnectorSite Site(uint? index) => index switch
    {
        0U => ConnectorSite.Top,
        1U => ConnectorSite.Left,
        2U => ConnectorSite.Bottom,
        3U => ConnectorSite.Right,
        _ => ConnectorSite.Automatic,
    };

    public ConnectorEndpoint Endpoint(D.StartConnection? connection) =>
        connection?.Id?.Value is { } id ? new ConnectorEndpoint(id.ToString(CultureInfo.InvariantCulture), Site(connection.Index?.Value)) : ConnectorEndpoint.Free;

    public ConnectorEndpoint Endpoint(D.EndConnection? connection) =>
        connection?.Id?.Value is { } id ? new ConnectorEndpoint(id.ToString(CultureInfo.InvariantCulture), Site(connection.Index?.Value)) : ConnectorEndpoint.Free;

    public ConnectorSite Facing(ConnectorSite site, (double X, double Y) point, DocumentRect target)
    {
        if (site != ConnectorSite.Automatic) return site;
        var distances = new (ConnectorSite Site, double Distance)[]
        {
            (ConnectorSite.Top, Math.Abs(point.Y - target.Top.Value)),
            (ConnectorSite.Left, Math.Abs(point.X - target.Left.Value)),
            (ConnectorSite.Bottom, Math.Abs(point.Y - (target.Top.Value + target.Height.Value))),
            (ConnectorSite.Right, Math.Abs(point.X - (target.Left.Value + target.Width.Value))),
        };
        return distances.MinBy(entry => entry.Distance).Site;
    }
}
