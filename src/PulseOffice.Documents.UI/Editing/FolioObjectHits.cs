using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Shapes;
using ObjectBox = PulseOffice.Documents.Layout.Tree.ObjectBox;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioObjectHits
{
    ObjectBox? At(PageBox page, double x, double y);

    ObjectBox? At(TextDocument document, PageBox page, double x, double y);

    ObjectBox? Find(DocumentLayout layout, string objectId, out int pageIndex);
}

public sealed class FolioObjectHits(IStrokeHit strokes) : IFolioObjectHits
{
    private const double StrokeTolerance = 4;

    private readonly ShapeOutline _falling = new([new ShapeFigure([new MoveSegment(new ShapePoint(0, 0)), new LineSegment(new ShapePoint(1, 1))])]);

    private readonly ShapeOutline _rising = new([new ShapeFigure([new MoveSegment(new ShapePoint(0, 1)), new LineSegment(new ShapePoint(1, 0))])]);

    public ObjectBox? At(PageBox page, double x, double y) => Hits(page, x, y).LastOrDefault();

    public ObjectBox? At(TextDocument document, PageBox page, double x, double y) =>
        Hits(page, x, y).LastOrDefault(box => document.Objects.Find(box.ObjectId) is not { } item || Stroke(item) is not { } path
            || strokes.Near(path, new StrokeFrame(box.Bounds.X, box.Bounds.Y, box.Bounds.Width, box.Bounds.Height), x, y, StrokeTolerance));

    private IEnumerable<ObjectBox> Hits(PageBox page, double x, double y) =>
        Objects(page)
            .Where(box => x >= box.Bounds.X && x <= box.Bounds.Right && y >= box.Bounds.Y && y <= box.Bounds.Bottom)
            .OrderBy(box => box.Layer == ObjectLayer.Behind ? 0 : box.Layer == ObjectLayer.Front ? 2 : 1);

    private ShapeOutline? Stroke(AnchoredObject item) => item.Content switch
    {
        EmbeddedContent { Value: ConnectorObject { Path.Figures.Count: > 0 } connector } => connector.Path,
        EmbeddedContent { Value: ShapeObject { Shape: ShapeKind.Line, Dimension: null } line } when Math.Abs(item.RotationDegrees) < 1e-9 && Math.Abs(line.RotationDegrees) < 1e-9 =>
            (line.FlipHorizontal != item.FlipHorizontal) != (line.FlipVertical != item.FlipVertical) ? _rising : _falling,
        _ => null,
    };

    public ObjectBox? Find(DocumentLayout layout, string objectId, out int pageIndex)
    {
        for (var index = 0; index < layout.Pages.Count; index++)
        {
            if (Objects(layout.Pages[index]).FirstOrDefault(box => box.ObjectId == objectId) is { } found)
            {
                pageIndex = index;
                return found;
            }
        }
        pageIndex = -1;
        return null;
    }

    private IEnumerable<ObjectBox> Objects(LayoutBox root)
    {
        foreach (var child in root.Children)
        {
            if (child is ObjectBox box) yield return box;
            foreach (var nested in Objects(child)) yield return nested;
        }
    }
}
