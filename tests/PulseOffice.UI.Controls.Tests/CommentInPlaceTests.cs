using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Controls.Review;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class CommentInPlaceTests
{
    private sealed class TypedBalloon(string typed) : ICommentBalloon
    {
        public CommentBalloonRequest? Request { get; private set; }
        public bool IsOpen => false;
        public TextBox? Editor => null;
        public Task<string?> AskAsync(CommentBalloonRequest request, CancellationToken ct = default) => Task.FromResult<string?>(typed);
        public void Show(CommentBalloonRequest request, Action<string> committed)
        {
            Request = request;
            committed(typed);
        }
        public void Commit() { }
        public void Cancel() { }
    }

    private static readonly CommentPlace Place = new(null!, new Rect(1, 2, 3, 4));

    [Theory]
    [InlineData("new text ", "new text")]
    [InlineData("old", null)]
    [InlineData("  ", null)]
    public void Only_a_changed_non_empty_text_is_committed(string typed, string? expected)
    {
        var balloon = new TypedBalloon(typed);
        string? changed = null;
        new CommentInPlace(balloon).Edit(Place, "old", text => changed = text);
        Assert.Equal(CommentBalloonKind.Edit, balloon.Request!.Kind);
        Assert.Equal("old", balloon.Request.Text);
        Assert.Equal(expected, changed);
    }
}
