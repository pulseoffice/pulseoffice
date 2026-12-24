using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Shapes;
using ObjectBox = PulseOffice.Documents.Layout.Tree.ObjectBox;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioObjectHits
{
    ObjectBox? At(PageBox page, double x, double y);

    ObjectBox? At(TextDocument document, PageBox page, double x, double y, string? editedParagraph = null);

    ObjectBox? Find(DocumentLayout layout, string objectId, out int pageIndex, int? preferredPage = null);
}

public sealed class FolioObjectHits(IObjectStrokeHit strokes) : IFolioObjectHits
{
    public ObjectBox? At(PageBox page, double x, double y) => Hits(page, x, y, null).LastOrDefault();

    public ObjectBox? At(TextDocument document, PageBox page, double x, double y, string? editedParagraph = null) =>
        Hits(page, x, y, editedParagraph).LastOrDefault(box => document.Objects.Find(box.ObjectId) is not { Content: EmbeddedContent { Value: { } content } } item
            || strokes.Hits(content, new StrokeFrame(box.Bounds.X, box.Bounds.Y, box.Bounds.Width, box.Bounds.Height), x, y,
                new StrokeHolder(item.FlipHorizontal, item.FlipVertical, item.RotationDegrees)));

    private IEnumerable<ObjectBox> Hits(PageBox page, double x, double y, string? editedParagraph) =>
        Reachable(page, x, y, editedParagraph)
            .Where(box => x >= box.Bounds.X && x <= box.Bounds.Right && y >= box.Bounds.Y && y <= box.Bounds.Bottom)
            .OrderBy(box => box.Layer == ObjectLayer.Behind ? 0 : 1).ThenBy(box => box.ZOrder);

    public ObjectBox? Find(DocumentLayout layout, string objectId, out int pageIndex, int? preferredPage = null)
    {
        if (preferredPage is { } preferred && preferred >= 0 && preferred < layout.Pages.Count && Objects(layout.Pages[preferred]).FirstOrDefault(box => box.ObjectId == objectId) is { } shown)
        {
            pageIndex = preferred;
            return shown;
        }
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

    private IEnumerable<ObjectBox> Reachable(PageBox page, double x, double y, string? editedParagraph)
    {
        var body = page.Body.Body;
        var inBody = body.Height > 0 && body.Contains(x, y);
        foreach (var child in page.Children)
        {
            if (child is AreaBox { Kind: AreaKind.Header or AreaKind.Footer } area && inBody && !Edited(area, editedParagraph)) continue;
            if (child is ObjectBox box) yield return box;
            foreach (var nested in Objects(child)) yield return nested;
        }
    }

    private bool Edited(AreaBox area, string? paragraph) => paragraph is not null && area.AllLines.Any(line => line.ParagraphId == paragraph);

    private IEnumerable<ObjectBox> Objects(LayoutBox root)
    {
        foreach (var child in root.Children)
        {
            if (child is ObjectBox box) yield return box;
            foreach (var nested in Objects(child)) yield return nested;
        }
    }
}
