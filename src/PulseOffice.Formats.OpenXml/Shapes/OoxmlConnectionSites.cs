using System.Globalization;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Drawing.Shapes.Geometry;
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
        var facing = Facing(site, end, bounds);
        if (KeepsSites(target) || Preset(target) is not { } preset) return Index(facing);
        double left = bounds.Left.Value, top = bounds.Top.Value, width = bounds.Width.Value, height = bounds.Height.Value;
        var sites = _engine.ConnectionSites(preset, width, height);
        if (sites.Count == 0) return Index(facing);
        var aim = site == ConnectorSite.Automatic ? end : facing switch
        {
            ConnectorSite.Top => (left + width / 2, top),
            ConnectorSite.Left => (left, top + height / 2),
            ConnectorSite.Bottom => (left + width / 2, top + height),
            _ => (left + width, top + height / 2),
        };
        return (uint)sites.Select((point, index) => (Index: index, Distance: Math.Pow(left + point.X * width - aim.Item1, 2) + Math.Pow(top + point.Y * height - aim.Item2, 2)))
            .MinBy(entry => entry.Distance).Index;
    }

    private PresetGeometry? Preset(SlideElement target) => target switch
    {
        ObjectElement { Content: ShapeObject { Computed: PresetGeometry preset } } => preset,
        ObjectElement { Content: ShapeObject { Computed: null } shape } when _presets.OoxmlName(shape.Shape) is { Length: > 0 } name && _engine.Knows(name) => new PresetGeometry(name),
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

    public bool KeepsSites(SlideElement target) =>
        target is TextElement || target is ObjectElement { Content: ShapeObject { Shape: ShapeKind.Rectangle or ShapeKind.RoundedRectangle } };

    public ConnectorSite Facing(ConnectorSite site, (double X, double Y) point, PulseOffice.Foundation.Units.DocumentRect target)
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
