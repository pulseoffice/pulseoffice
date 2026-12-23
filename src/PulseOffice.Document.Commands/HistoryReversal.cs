namespace PulseOffice.Document.Commands;

public interface IHistoryReversal
{
    void Revert(UndoStack history, UndoStackMark mark);
}

public sealed class UndoToStatePoint : IHistoryReversal
{
    public void Revert(UndoStack history, UndoStackMark mark)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(mark);
        while (!ReferenceEquals(history.StatePoint, mark.StatePoint) && history.CanUndo) history.Undo();
        history.RestoreRedo(mark);
    }
}

public sealed class RedoToStatePoint : IHistoryReversal
{
    public void Revert(UndoStack history, UndoStackMark mark)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(mark);
        while (!ReferenceEquals(history.StatePoint, mark.StatePoint) && history.CanRedo) history.Redo();
        history.RestoreRedo(mark);
    }
}

public interface IHistoryReversals
{
    IHistoryReversal For(string commandId);
}

public sealed class HistoryReversals(UndoToStatePoint undo, RedoToStatePoint redo) : IHistoryReversals
{
    public IHistoryReversal For(string commandId) => commandId == "shell.edit.undo" ? redo : undo;
}
