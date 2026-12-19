using PulseOffice.Documents.Commenting;
using PulseOffice.Documents.Protection;
using PulseOffice.UI.Controls.Review;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioCommentInPlace
{
    bool Edit(FolioEditor editor, CommentPlace place, string commentId);
}

public sealed class FolioCommentInPlace(ICommentAnchors anchors, ICommentEditing comments, IEditGuard guard, ICommentBalloon balloons) : IFolioCommentInPlace
{
    public bool Edit(FolioEditor editor, CommentPlace place, string commentId)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(place);
        if (anchors.Find(editor.Document, commentId) is not { } anchor) return false;
        var current = string.Join("\n", anchor.Comment.Content.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().Select(paragraph => paragraph.Text));
        balloons.Show(new CommentBalloonRequest(place, CommentBalloonKind.Edit) { Text = current }, text =>
        {
            if (text == current || text.Length == 0 || editor.ReadOnly() || !guard.CanComment(editor.Document)) return;
            editor.Change(() => comments.Edit(editor.Document, editor.History, commentId, text));
        });
        return true;
    }
}
