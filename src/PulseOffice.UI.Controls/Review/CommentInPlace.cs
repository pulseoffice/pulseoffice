namespace PulseOffice.UI.Controls.Review;

public interface ICommentInPlace
{
    void Edit(CommentPlace place, string current, Action<string> changed, Func<IReadOnlyList<string>>? people = null);
}

public sealed class CommentInPlace(ICommentBalloon balloons) : ICommentInPlace
{
    public void Edit(CommentPlace place, string current, Action<string> changed, Func<IReadOnlyList<string>>? people = null)
    {
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(changed);
        balloons.Show(new CommentBalloonRequest(place, CommentBalloonKind.Edit) { Text = current, People = people }, typed =>
        {
            var text = typed.Trim();
            if (text.Length > 0 && text != current.Trim()) changed(text);
        });
    }
}
