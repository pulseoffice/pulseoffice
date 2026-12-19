using Avalonia;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Review;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckCommentInPlace(DeckViewState state, SlideView canvas)
{
    public ICommentInPlace? InPlace { get; set; }

    public void Attach() => canvas.CommentEditRequested += OnEditRequested;

    public CommentPlace? AnchorAt(PulseOffice.Foundation.Units.Twip x, PulseOffice.Foundation.Units.Twip y) =>
        canvas.IsEffectivelyVisible && canvas.Slide is not null ? new CommentPlace(canvas, canvas.MarkerAt(x, y)) : null;

    private void OnEditRequested(object? sender, (SlideComment Comment, Rect Marker) e)
    {
        if (InPlace is not { } inPlace || state.Target is not { } target || canvas.Slide is not { } slide) return;
        inPlace.Edit(new CommentPlace(canvas, e.Marker), e.Comment.Text, text =>
        {
            if (state.Target == target && slide.Comments.Contains(e.Comment)) target.Actions.EditComment(slide, e.Comment, text);
        });
    }
}
