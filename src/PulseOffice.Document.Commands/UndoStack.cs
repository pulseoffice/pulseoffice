namespace PulseOffice.Document.Commands;

public sealed class UndoStack
{
    private readonly List<IUndoableAction> _done = [];
    private readonly List<IUndoableAction> _undone = [];
    private readonly int _capacity;

    private List<IUndoableAction>? _transaction;
    private string? _transactionDescription;
    private IUndoMergeKey? _transactionKey;
    private bool _transactionLabelled;
    private object? _transactionOwner;
    private readonly AsyncLocal<object?> _flowOwner = new();

    private readonly IUndoApplication _application;
    private readonly TimeProvider _time;
    private IUndoableAction? _closedForMerging;
    private long _lastPush;

    public static readonly TimeSpan MergePause = TimeSpan.FromSeconds(5);

    public UndoStack(int capacity = 200, IUndoApplication? application = null, TimeProvider? time = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _application = application ?? ImmediateUndoApplication.Instance;
        _time = time ?? TimeProvider.System;
    }

    public void EndMerging()
    {
        if (_done.Count > 0) _closedForMerging = _done[^1];
    }

    public bool CanUndo => _done.Count > 0;
    public bool CanRedo => _undone.Count > 0;

    public object? StatePoint => _done.Count > 0 ? _done[^1] : _base;

    private object? _base;

    public string? UndoDescription => _done.Count > 0 ? _done[^1].Description : null;
    public string? RedoDescription => _undone.Count > 0 ? _undone[^1].Description : null;

    public IReadOnlyList<string> DoneDescriptions => [.. _done.Select(action => action.Description)];

    public IReadOnlyList<string> UndoneDescriptions => [.. Enumerable.Reverse(_undone).Select(action => action.Description)];

    public void Undo(int steps)
    {
        for (var step = 0; step < steps && CanUndo && _transaction is null; step++) Undo();
    }

    public void Redo(int steps)
    {
        for (var step = 0; step < steps && CanRedo && _transaction is null; step++) Redo();
    }

    public event EventHandler? Changed;

    public event EventHandler? ChangedOutsideHistory;

    public void ApplyOutsideHistory(Action change)
    {
        ArgumentNullException.ThrowIfNull(change);

        change();

        ChangedOutsideHistory?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Push(IUndoableAction action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_transaction is not null && (_transactionOwner is null || ReferenceEquals(_flowOwner.Value, _transactionOwner)))
        {
            _transaction.Add(action);
            return;
        }

        _undone.Clear();

        var now = _time.GetTimestamp();
        var paused = _time.GetElapsedTime(_lastPush, now) > MergePause;
        _lastPush = now;

        if (_done.Count > 0 && !paused && !ReferenceEquals(_done[^1], _closedForMerging) && action.TryMergeWith(_done[^1]))
        {
            _done[^1] = action;
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        _done.Add(action);
        if (_done.Count > _capacity)
        {
            _base = _done[0];
            _done.RemoveAt(0);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (_done.Count == 0 || _transaction is not null) return;

        var action = _done[^1];
        _application.Apply(action.Undo);

        _done.RemoveAt(_done.Count - 1);
        _undone.Add(action);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (_undone.Count == 0 || _transaction is not null) return;

        var action = _undone[^1];
        _application.Apply(action.Redo);

        _undone.RemoveAt(_undone.Count - 1);
        _done.Add(action);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IDisposable BeginTransaction(string description) => BeginTransaction(description, null);

    public IDisposable BeginTransaction(string description, IUndoMergeKey? mergeKey) => Begin(description, mergeKey, labelled: false);

    public IDisposable BeginLabelledStep(string description) => Begin(description, null, labelled: true);

    private IDisposable Begin(string description, IUndoMergeKey? mergeKey, bool labelled)
    {
        if (_transaction is not null) return new NestedScope();

        _transaction = [];
        _transactionDescription = description;
        _transactionKey = mergeKey;
        _transactionLabelled = labelled;
        _transactionOwner = labelled ? new object() : null;
        _flowOwner.Value = _transactionOwner;

        return new TransactionScope(this);
    }

    private void EndTransaction()
    {
        var actions = _transaction;
        var description = _transactionDescription;
        var key = _transactionKey;
        var labelled = _transactionLabelled;

        _transaction = null;
        _transactionDescription = null;
        _transactionKey = null;
        _transactionLabelled = false;
        _transactionOwner = null;
        _flowOwner.Value = null;

        if (actions is null || actions.Count == 0) return;

        if (key is not null) Push(new MergeableAction(description ?? string.Empty, actions, key));
        else Push(actions.Count == 1 && !labelled
            ? actions[0]
            : new CompositeAction(description ?? string.Empty, actions));
    }

    public UndoStackMark Mark() => new(StatePoint, [.. _undone]);

    public void RestoreRedo(UndoStackMark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        if (_transaction is not null || !ReferenceEquals(StatePoint, mark.StatePoint)) return;
        _undone.Clear();
        _undone.AddRange(mark.Undone);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void DiscardRedo()
    {
        if (_undone.Count == 0 || _transaction is not null) return;
        _undone.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _base = _done.Count > 0 ? new object() : _base;
        _done.Clear();
        _undone.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class TransactionScope(UndoStack stack) : IDisposable
    {
        public void Dispose() => stack.EndTransaction();
    }

    private sealed class NestedScope : IDisposable
    {
        public void Dispose() { }
    }
}

public sealed record UndoStackMark(object? StatePoint, IReadOnlyList<IUndoableAction> Undone);
