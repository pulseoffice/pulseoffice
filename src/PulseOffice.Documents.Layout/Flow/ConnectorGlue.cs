using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using ObjectBox = PulseOffice.Documents.Layout.Tree.ObjectBox;

namespace PulseOffice.Documents.Layout.Flow;

public interface IConnectorGlue
{
    bool Settle(TextDocument document, DocumentLayout layout);

    string? TargetAt(TextDocument document, DocumentLayout layout, int page, double x, double y);
}

public sealed class ConnectorGlue(IConnectorFramer framer) : IConnectorGlue
{
    private const int Tolerance = 1;

    private readonly SegmentEnds _ends = new();

    public string? TargetAt(TextDocument document, DocumentLayout layout, int page, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layout);
        if (page < 0 || page >= layout.Pages.Count) return null;
        return layout.Pages[page].AllObjects
            .Where(box => box.Bounds.X <= x && x <= box.Bounds.X + box.Bounds.Width && box.Bounds.Y <= y && y <= box.Bounds.Y + box.Bounds.Height)
            .Where(box => document.Objects.Find(box.ObjectId) is { } item && Gluable(item))
            .OrderByDescending(box => document.Objects.Find(box.ObjectId)!.ZOrder)
            .Select(box => box.ObjectId)
            .FirstOrDefault();
    }

    public bool Settle(TextDocument document, DocumentLayout layout)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layout);
        var settled = false;
        var routed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in layout.Pages)
        {
            var boxes = page.AllObjects.GroupBy(box => box.ObjectId, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            foreach (var box in boxes.Values)
            {
                if (document.Objects.Find(box.ObjectId) is not { Content: EmbeddedContent { Value: ConnectorObject connector } content } item
                    || !(connector.Start.IsAttached || connector.End.IsAttached)
                    || item.Anchor is AsCharacterAnchor
                    || item.Placement is not { HorizontalAlign: ObjectAlignment.None, VerticalAlign: ObjectAlignment.None }
                    || !routed.Add(box.ObjectId)) continue;
                var ends = _ends.Of(connector.Path).ToList();
                if (ends.Count == 0) continue;
                var from = End(connector.Start, boxes, box, ends[0]);
                var to = End(connector.End, boxes, box, ends[^1]);
                if (from is null || to is null) continue;
                if (framer.Frame(connector, from.Value, to.Value) is not { } framed) continue;
                if (Apply(document, item, content, connector, framed, Twips(box.Bounds))) settled = true;
            }
        }
        return settled;
    }

    private bool Apply(TextDocument document, AnchoredObject item, EmbeddedContent content, ConnectorObject connector, FramedConnector framed, ConnectorBox shown)
    {
        var placement = item.Placement with
        {
            X = new Twip((int)Math.Round(item.Placement.X.Value + framed.Left - shown.X)),
            Y = new Twip((int)Math.Round(item.Placement.Y.Value + framed.Top - shown.Y)),
        };
        var size = new DocumentSize(new Twip((int)Math.Round(framed.Width)), new Twip((int)Math.Round(framed.Height)));
        if (Close(placement.X, item.Placement.X) && Close(placement.Y, item.Placement.Y)
            && Close(size.Width, item.Size.Width) && Close(size.Height, item.Size.Height)
            && SameEnds(connector.Path, framed.Path)) return false;
        var routed = item.CopyAs(item.Id, item.Anchor, new EmbeddedContent(connector with { Path = framed.Path }, content.Story, content.MemberStories));
        routed.Placement = placement;
        routed.Size = size;
        document.Objects.Exchange(routed);
        return true;
    }

    private ConnectorBox? End(ConnectorEndpoint endpoint, IReadOnlyDictionary<string, ObjectBox> boxes, ObjectBox own, ShapePoint end)
    {
        if (endpoint.ObjectId is { Length: > 0 } target)
            return boxes.TryGetValue(target, out var glued) ? Twips(glued.Bounds) : null;
        var bounds = own.Bounds;
        return new ConnectorBox((bounds.X + end.X * bounds.Width) * Twip.PerPoint, (bounds.Y + end.Y * bounds.Height) * Twip.PerPoint, 0, 0);
    }

    private ConnectorBox Twips(LayoutRect bounds) =>
        new(bounds.X * Twip.PerPoint, bounds.Y * Twip.PerPoint, bounds.Width * Twip.PerPoint, bounds.Height * Twip.PerPoint);

    private bool SameEnds(ShapeOutline current, ShapeOutline routed)
    {
        var before = _ends.Of(current).ToList();
        var after = _ends.Of(routed).ToList();
        return before.Count == after.Count
            && before.Zip(after).All(pair => Math.Abs(pair.First.X - pair.Second.X) < 1e-3 && Math.Abs(pair.First.Y - pair.Second.Y) < 1e-3);
    }

    private bool Close(Twip first, Twip second) => Math.Abs(first.Value - second.Value) <= Tolerance;

    private bool Gluable(AnchoredObject item) =>
        item.Content switch
        {
            EmbeddedContent { Value: ConnectorObject } or EmbeddedContent { Value: ShapeObject { Shape: ShapeKind.Line } } => false,
            EmbeddedContent { Value: PulseOffice.Drawing.Freeform.FreeformObject freeform } => freeform.Path.Figures.Any(figure => figure.Closed) || freeform.Path.Filled,
            _ => true,
        };
}
