using PulseOffice.Document.Commands;
using Xunit;

namespace PulseOffice.Document.Commands.Tests;

public sealed class UndoStackStepsTests
{
    [Fact]
    public void Steps_are_listed_and_undone_or_redone_in_one_call()
    {
        var value = 0;
        var stack = new UndoStack();
        foreach (var name in new[] { "a", "b", "c" })
            stack.Push(new DelegateAction(name, () => value++, () => value--));
        value = 3;

        stack.Undo(2);

        Assert.Equal(1, value);
        Assert.Equal(["a"], stack.DoneDescriptions);
        Assert.Equal(["b", "c"], stack.UndoneDescriptions);

        stack.Redo(5);

        Assert.Equal(3, value);
        Assert.Equal(["a", "b", "c"], stack.DoneDescriptions);
        Assert.Empty(stack.UndoneDescriptions);
    }
}
