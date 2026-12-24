using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Documents.UI.Editing;

public sealed record ObjectDrop(int Page, double Left, double Top, double PointerX, double PointerY);

public enum ObjectAnchorKind
{
    Page,
    Paragraph,
    Character,
    AsCharacter,
}

public interface IFolioObjectMover
{
    bool Move(FolioEditor editor, string objectId, ObjectDrop drop);

    bool Reanchor(FolioEditor editor, string objectId, ObjectAnchorKind kind);

    bool Nudge(FolioEditor editor, string objectId, double dx, double dy);

    bool Resize(FolioEditor editor, string objectId, double dWidth, double dHeight);
}

public sealed class FolioObjectMover(IObjectArrangement arrangement, IFolioObjectHits hits, IStoryPlaces places) : IFolioObjectMover
{
    public bool Reanchor(FolioEditor editor, string objectId, ObjectAnchorKind kind)
    {
        if (editor.ReadOnly() || editor.Document.Objects.Find(objectId) is not { } item || Kind(item.Anchor) == kind || editor.Objects.Locked(item)) return false;
        var layout = editor.Layout;
        var queries = editor.Services.Queries;
        var box = hits.Find(layout, objectId, out var page, editor.ObjectPage);
        var at = box is null ? editor.Caret : queries.HitTest(layout, page, box.Bounds.X + 1, box.Bounds.Y + 1) ?? editor.Caret;
        var current = item.Anchor.Accept(new AnchorParagraph());
        var host = current is null ? editor.Document.Body : editor.Services.Stories.Find(editor.Document, current).Story;
        if (!SameStory(editor, at.ParagraphId, host))
            at = current is null ? editor.Caret : new DocumentPosition(current, 0);
        if (kind != ObjectAnchorKind.Page && editor.RefusesEdit(at.ParagraphId)) return false;
        var shown = box?.Bounds ?? default;
        ObjectAnchor anchor = kind switch
        {
            ObjectAnchorKind.Page => new PageAnchor(Math.Max(1, page + 1)),
            ObjectAnchorKind.Character => new CharacterAnchor(at.ParagraphId),
            ObjectAnchorKind.AsCharacter => new AsCharacterAnchor(at.ParagraphId),
            _ => new ParagraphAnchor(at.ParagraphId),
        };
        var placement = kind switch
        {
            ObjectAnchorKind.Page => new ObjectPlacement(Points(shown.X), Points(shown.Y)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page },
            ObjectAnchorKind.AsCharacter => new ObjectPlacement(Twip.Zero, Twip.Zero),
            _ => box is null ? new ObjectPlacement(Twip.Zero, Twip.Zero) : Placed(layout, item, page, at.ParagraphId, shown),
        };
        arrangement.Reanchor(editor.Document, editor.History, objectId, anchor, placement, kind is ObjectAnchorKind.Character or ObjectAnchorKind.AsCharacter ? at : null);
        editor.Normalize();
        editor.SelectObject(objectId);
        editor.Refresh();
        return true;
    }

    public ObjectAnchorKind Kind(ObjectAnchor anchor) => anchor switch
    {
        PageAnchor => ObjectAnchorKind.Page,
        CharacterAnchor => ObjectAnchorKind.Character,
        AsCharacterAnchor => ObjectAnchorKind.AsCharacter,
        _ => ObjectAnchorKind.Paragraph,
    };

    public bool Move(FolioEditor editor, string objectId, ObjectDrop drop)
    {
        if (editor.ReadOnly() || editor.Document.Objects.Find(objectId) is not { } item || editor.Objects.Locked(item)) return false;
        var layout = editor.Layout;
        if (drop.Page < 0 || drop.Page >= layout.Pages.Count) return false;
        var queries = editor.Services.Queries;
        switch (item.Anchor)
        {
            case PageAnchor:
                Change(editor, objectId, target =>
                {
                    target.Anchor = new PageAnchor(drop.Page + 1);
                    target.Placement = new ObjectPlacement(Points(drop.Left), Points(drop.Top)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page };
                }, null);
                return true;
            case AsCharacterAnchor:
                if (queries.HitTest(layout, drop.Page, drop.PointerX, drop.PointerY) is not { } inline || editor.RefusesEdit(inline.ParagraphId)) return false;
                Change(editor, objectId, target => target.Anchor = new AsCharacterAnchor(inline.ParagraphId), inline);
                return true;
            default:
                if (item.Anchor.Accept(new AnchorParagraph()) is not { } current) return false;
                var home = editor.Services.Stories.Find(editor.Document, current).Story;
                if (queries.HitTest(layout, drop.Page, drop.PointerX, drop.PointerY) is not { } at || !SameStory(editor, at.ParagraphId, home)) at = new DocumentPosition(current, 0);
                if (editor.RefusesEdit(at.ParagraphId)) return false;
                var size = hits.Find(layout, objectId, out _, editor.ObjectPage)?.Bounds ?? new LayoutRect(0, 0, item.Size.Width.ToPoints(), item.Size.Height.ToPoints());
                var placement = Placed(layout, item, drop.Page, at.ParagraphId, size with { X = drop.Left, Y = drop.Top });
                var character = item.Anchor is CharacterAnchor;
                Change(editor, objectId, target =>
                {
                    target.Anchor = character ? new CharacterAnchor(at.ParagraphId) : new ParagraphAnchor(at.ParagraphId);
                    target.Placement = placement;
                }, character ? at : null);
                editor.SelectObject(objectId, drop.Page);
                return true;
        }
    }

    private bool SameStory(FolioEditor editor, string paragraphId, PulseOffice.Documents.Blocks.BlockContainer story) =>
        ReferenceEquals(editor.Services.Stories.Find(editor.Document, paragraphId).Story, story);

    private ObjectPlacement Placed(DocumentLayout layout, AnchoredObject item, int page, string paragraphId, LayoutRect shown)
    {
        if (places.Find(layout, page, paragraphId) is not { } place)
            return new ObjectPlacement(Points(shown.X), Points(shown.Y)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page };
        if (!place.Contained || place.Line.Story == StoryKind.Cell && !item.LayoutInCell)
            return new ObjectPlacement(Points(shown.X), Points(shown.Y - place.Line.Top)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Paragraph };
        var local = place.Local(shown);
        return new ObjectPlacement(Points(local.X - place.Line.ColumnLeft), Points(local.Y - place.Line.Top)) { Horizontal = HorizontalRelation.Column, Vertical = VerticalRelation.Paragraph };
    }

    public bool Nudge(FolioEditor editor, string objectId, double dx, double dy)
    {
        if (editor.ReadOnly() || editor.Document.Objects.Find(objectId) is not { Anchor: not AsCharacterAnchor } item || editor.Objects.Locked(item)) return false;
        var bounds = hits.Find(editor.Layout, objectId, out var page, editor.ObjectPage)?.Bounds;
        var aligned = item.Placement is not { HorizontalAlign: ObjectAlignment.None, VerticalAlign: ObjectAlignment.None };
        var settled = aligned && bounds is { } shown && item.Anchor.Accept(new AnchorParagraph()) is { } anchor && places.Find(editor.Layout, page, anchor) is { Contained: true }
            ? Placed(editor.Layout, item, page, anchor, shown.Offset(dx, dy)) : null;
        Change(editor, objectId, target => target.Placement = settled ?? Nudged(target.Placement, bounds, dx, dy), null);
        return true;
    }

    public bool Resize(FolioEditor editor, string objectId, double dWidth, double dHeight)
    {
        if (editor.ReadOnly() || editor.Document.Objects.Find(objectId) is not { } item || editor.Objects.Locked(item)) return false;
        var width = Math.Max(1, item.Size.Width.ToPoints() + dWidth);
        var height = Math.Max(1, item.Size.Height.ToPoints() + dHeight);
        Change(editor, objectId, target => target.Size = new DocumentSize(Points(width), Points(height)), null);
        return true;
    }

    private ObjectPlacement Nudged(ObjectPlacement placement, LayoutRect? bounds, double dx, double dy)
    {
        var nudged = placement with { X = Points(placement.X.ToPoints() + dx), Y = Points(placement.Y.ToPoints() + dy) };
        if (bounds is not { } box) return nudged;
        if (placement.HorizontalAlign != ObjectAlignment.None)
            nudged = nudged with { X = Points(box.X + dx), Horizontal = HorizontalRelation.Page, HorizontalAlign = ObjectAlignment.None };
        if (placement.VerticalAlign != ObjectAlignment.None)
            nudged = nudged with { Y = Points(box.Y + dy), Vertical = VerticalRelation.Page, VerticalAlign = ObjectAlignment.None };
        return nudged;
    }

    private void Change(FolioEditor editor, string objectId, Action<AnchoredObject> change, DocumentPosition? markAt)
    {
        editor.Services.Editor.ChangeObject(editor.Document, editor.History, objectId, change, markAt);
        editor.Normalize();
        editor.SelectObject(objectId);
        editor.Refresh();
    }

    private Twip Points(double value) => Twip.FromPoints(value);
}
