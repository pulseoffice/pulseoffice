using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Presentations;

public interface IDeckConnectors
{
    ObjectElement? Connect(Slide slide, ObjectElement from, ObjectElement to, string id, ConnectorKind kind,
        ConnectorSite fromSite = ConnectorSite.Automatic, ConnectorSite toSite = ConnectorSite.Automatic);

    bool Reroute(Slide slide);

    ObjectElement? Resite(Slide slide, ObjectElement placed, ConnectorSite startSite, ConnectorSite endSite);
}

public sealed class DeckConnectors(IConnectorFramer framer) : IDeckConnectors
{
    public ObjectElement? Connect(Slide slide, ObjectElement from, ObjectElement to, string id, ConnectorKind kind,
        ConnectorSite fromSite = ConnectorSite.Automatic, ConnectorSite toSite = ConnectorSite.Automatic)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (ReferenceEquals(from, to) || from.Id == to.Id) return null;

        var connector = new ConnectorObject
        {
            Id = id,
            Shape = kind,
            Start = new ConnectorEndpoint(from.Id, fromSite),
            End = new ConnectorEndpoint(to.Id, toSite),
        };

        var z = slide.Elements.Count == 0 ? 0 : slide.Elements.Max(e => e.ZOrder) + 1;
        return Reroute(slide, new ObjectElement { Id = id, ZOrder = z, Content = connector });
    }

    public bool Reroute(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var changed = false;

        foreach (var element in slide.Elements.OfType<ObjectElement>()
            .Where(e => e.Content is ConnectorObject).ToList())
        {
            if (Reroute(slide, element) is { } updated)
            {
                slide.Replace(updated);
                changed = true;
            }
        }

        return changed;
    }

    public ObjectElement? Resite(Slide slide, ObjectElement placed, ConnectorSite startSite, ConnectorSite endSite)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(placed);
        if (placed.Content is not ConnectorObject connector) return null;

        var resited = placed with
        {
            Content = connector with
            {
                Start = connector.Start with { Site = startSite },
                End = connector.End with { Site = endSite },
            },
        };
        return Reroute(slide, resited) ?? resited;
    }

    private ObjectElement? Reroute(Slide slide, ObjectElement placed)
    {
        if (placed.Content is not ConnectorObject connector) return null;
        var from = Find(slide, connector.Start.ObjectId);
        var to = Find(slide, connector.End.ObjectId);
        if (from is null && to is null) return null;
        var ends = _ends.Of(connector.Path).ToList();
        if ((from is null || to is null) && ends.Count == 0) return null;

        var fromBox = from is not null ? Box(from) : Point(placed, ends[0]);
        var toBox = to is not null ? Box(to) : Point(placed, ends[^1]);
        if (framer.Frame(connector, fromBox, toBox) is not { } framed) return null;

        var bounds = new DocumentRect(
            new Twip((int)Math.Round(framed.Left)), new Twip((int)Math.Round(framed.Top)),
            new Twip((int)Math.Round(framed.Width)), new Twip((int)Math.Round(framed.Height)));

        return placed with { Bounds = bounds, RotationDegrees = 0, Content = connector with { Path = framed.Path } };
    }

    private readonly SegmentEnds _ends = new();

    private ConnectorBox Point(SlideElement placed, ShapePoint end) => new(
        Math.Round(placed.Bounds.Left.Value + end.X * placed.Bounds.Width.Value),
        Math.Round(placed.Bounds.Top.Value + end.Y * placed.Bounds.Height.Value), 0, 0);

    private ConnectorBox Box(SlideElement element) => new(
        element.Bounds.Left.Value, element.Bounds.Top.Value,
        element.Bounds.Width.Value, element.Bounds.Height.Value);

    private SlideElement? Find(Slide slide, string? id) =>
        id is null ? null : slide.Elements.FirstOrDefault(e => e.Id == id && e is not ObjectElement { Content: ConnectorObject });
}
