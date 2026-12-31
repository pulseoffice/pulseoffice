using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;

namespace PulseOffice.Formats;

public sealed record GluedEnd(ObjectElement Connector, SlideElement Target, ConnectorEndpoint Endpoint, bool AtStart);

public sealed class SlideConnectorGlue
{
    public void Resolve(Slide slide, Func<string, string?> elementOf, Func<GluedEnd, ConnectorSite> siteOf)
    {
        ArgumentNullException.ThrowIfNull(slide);
        foreach (var element in slide.Elements.OfType<ObjectElement>().Where(element => element.Content is ConnectorObject).ToList())
        {
            var connector = (ConnectorObject)element.Content;
            var start = Glued(slide, element, connector.Start, atStart: true, elementOf, siteOf);
            var end = Glued(slide, element, connector.End, atStart: false, elementOf, siteOf);
            if (start == connector.Start && end == connector.End) continue;
            slide.Replace(element with { Content = connector with { Start = start, End = end } });
        }
    }

    private ConnectorEndpoint Glued(Slide slide, ObjectElement connector, ConnectorEndpoint endpoint, bool atStart,
        Func<string, string?> elementOf, Func<GluedEnd, ConnectorSite> siteOf)
    {
        if (endpoint.ObjectId is not { Length: > 0 } raw || elementOf(raw) is not { } id || id == connector.Id) return ConnectorEndpoint.Free;
        if (slide.Elements.FirstOrDefault(candidate => candidate.Id == id) is not { } target) return ConnectorEndpoint.Free;
        return new ConnectorEndpoint(id, siteOf(new GluedEnd(connector, target, endpoint, atStart)));
    }
}
