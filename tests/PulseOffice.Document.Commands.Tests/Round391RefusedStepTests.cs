using Xunit;

namespace PulseOffice.Document.Commands.Tests;

public sealed class Round391RefusedStepTests
{
    private static HistoryReversals Reversals() => new(new UndoToStatePoint(), new RedoToStatePoint());

    [Fact]
    public void A_refused_command_leaves_no_redo_step_and_gives_back_the_earlier_ones()
    {
        var value = 0;
        var stack = new UndoStack();
        stack.Push(new DelegateAction("Earlier", () => value = 1, () => value = 0));
        stack.Undo();
        var mark = stack.Mark();

        value = 2;
        stack.Push(new DelegateAction("Forbidden", () => value = 2, () => value = 0));
        Reversals().For("folio.insert.envelope").Revert(stack, mark);

        Assert.Equal(0, value);
        Assert.Equal(["Earlier"], stack.UndoneDescriptions);
    }

    [Fact]
    public void A_refused_undo_is_redone_and_the_redo_list_is_the_one_found()
    {
        var stack = new UndoStack();
        stack.Push(new DelegateAction("Kept", () => { }, () => { }));
        var mark = stack.Mark();

        stack.Undo();
        Reversals().For("shell.edit.undo").Revert(stack, mark);

        Assert.Equal(["Kept"], stack.DoneDescriptions);
        Assert.False(stack.CanRedo);
    }
}
