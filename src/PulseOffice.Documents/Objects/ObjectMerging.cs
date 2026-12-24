using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Documents.Objects;

public interface IObjectMerging
{
    bool CanMerge(TextDocument document, IReadOnlyList<string> objectIds);

    IReadOnlyList<string> Merge(TextDocument document, UndoStack history, IReadOnlyList<PlacedBox> boxes, int page, ShapeMerge operation);
}

public sealed class ObjectMerging(IShapeMerging merging) : IObjectMerging
{
    public bool CanMerge(TextDocument document, IReadOnlyList<string> objectIds)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(objectIds);
        return objectIds.Count > 1 && objectIds.All(id => document.Objects.Find(id) is { Content: EmbeddedContent { Value: var value }, Anchor: not AsCharacterAnchor } && merging.Merges(value));
    }

    public IReadOnlyList<string> Merge(TextDocument document, UndoStack history, IReadOnlyList<PlacedBox> boxes, int page, ShapeMerge operation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(boxes);
        if (!CanMerge(document, [.. boxes.Select(box => box.ObjectId)])) return [];
        var items = boxes.Select(box => document.Objects.Find(box.ObjectId)!).ToList();
        var sources = boxes.Zip(items, (box, item) => new MergeSource(((EmbeddedContent)item.Content).Value, box.X, box.Y, box.Width, box.Height)
        {
            RotationDegrees = item.RotationDegrees,
            HoldsText = item.Content.Story is not null || ((EmbeddedContent)item.Content).Value is ShapeObject { Text.Length: > 0 },
        }).ToList();
        var pieces = merging.Merge(operation, sources, () => document.NextId("o"));
        if (pieces.Count == 0) return [];

        var reference = items[0];
        var order = items.Min(item => item.ZOrder);
        var recorder = new EditRecorder(document, "merge-shapes");
        recorder.Touch(document.Objects, () => document.Objects.All, document.Objects.Replace);
        foreach (var item in items) document.Objects.Remove(item.Id);
        var story = reference.Content.Story;
        foreach (var piece in pieces)
        {
            document.Objects.Add(new AnchoredObject(piece.Shape.Id, new PageAnchor(page + 1), new EmbeddedContent(piece.Shape, piece.Shape is ShapeObject ? story : null),
                new DocumentSize(Twip.FromPoints(Math.Max(1, piece.Width)), Twip.FromPoints(Math.Max(1, piece.Height))))
            {
                Placement = new ObjectPlacement(Twip.FromPoints(piece.X), Twip.FromPoints(piece.Y)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page },
                Wrap = reference.Wrap,
                WrapSpacing = reference.WrapSpacing,
                WrapFirstParagraph = reference.WrapFirstParagraph,
                InBackground = reference.InBackground,
                ZOrder = order++,
            });
        }
        recorder.Commit(history);
        return [.. pieces.Select(piece => piece.Shape.Id)];
    }
}
