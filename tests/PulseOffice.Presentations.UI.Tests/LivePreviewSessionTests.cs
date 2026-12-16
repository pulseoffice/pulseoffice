using PulseOffice.Document.Commands;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class LivePreviewSessionTests
{
    private int _value;

    private void Set(UndoStack history, int value)
    {
        var before = _value;
        _value = value;
        history.Push(new DelegateAction("set", () => _value = value, () => _value = before));
        history.Push(new DelegateAction("again", () => { }, () => { }));
    }

    [Fact]
    public void Each_preview_replaces_the_last_one_as_a_single_step_and_reverting_leaves_no_trace()
    {
        var history = new UndoStack();
        var session = new LivePreviewSession(history, "preview");

        session.Show(() => Set(history, 1));
        session.Show(() => Set(history, 2));

        Assert.Equal(2, _value);
        Assert.Single(history.DoneDescriptions);
        session.Revert();
        Assert.Equal(0, _value);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void A_step_made_after_the_preview_keeps_the_preview_instead_of_undoing_the_other_step()
    {
        var history = new UndoStack();
        var session = new LivePreviewSession(history, "preview");

        session.Show(() => Set(history, 3));
        history.Push(new DelegateAction("other", () => { }, () => { }));
        session.Revert();

        Assert.Equal(3, _value);
        Assert.Equal(2, history.DoneDescriptions.Count);
    }
}
