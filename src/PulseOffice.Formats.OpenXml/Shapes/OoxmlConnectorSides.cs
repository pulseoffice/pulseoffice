using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Formats.OpenXml;

internal sealed class OoxmlConnectorSides
{
    private const double Tolerance = 1e-6;

    private readonly SegmentPoints _points = new();

    public (ConnectorSite Start, ConnectorSite End) Of(ConnectorObject connector, double width, double height)
    {
        var start = connector.Start.Site;
        var end = connector.End.Site;
        if (start != ConnectorSite.Automatic && end != ConnectorSite.Automatic) return (start, end);
        var points = _points.Of(connector.Path).Select(point => (X: point.X * width, Y: point.Y * height)).ToList();
        return (start == ConnectorSite.Automatic ? Leaving(points) ?? ConnectorSite.Bottom : start,
            end == ConnectorSite.Automatic ? Leaving(Enumerable.Reverse(points)) ?? ConnectorSite.Top : end);
    }

    private ConnectorSite? Leaving(IEnumerable<(double X, double Y)> points)
    {
        (double X, double Y)? origin = null;
        foreach (var point in points)
        {
            origin ??= point;
            var (across, down) = (point.X - origin.Value.X, point.Y - origin.Value.Y);
            if (Math.Abs(across) <= Tolerance && Math.Abs(down) <= Tolerance) continue;
            return Math.Abs(across) >= Math.Abs(down)
                ? across > 0 ? ConnectorSite.Right : ConnectorSite.Left
                : down > 0 ? ConnectorSite.Bottom : ConnectorSite.Top;
        }
        return null;
    }
}
