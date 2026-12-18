using PulseOffice.Document.Forms;

namespace PulseOffice.Document.Commands;

public sealed class RecordedMacroLibrary(IMacroLibrary inner, UndoStack history, string description, IMacroReferences? references = null) : IMacroLibrary
{
    public IReadOnlyList<DocumentMacro> All => inner.All;

    public DocumentMacro? Find(string name) => inner.Find(name);

    public void Store(DocumentMacro macro)
    {
        ArgumentNullException.ThrowIfNull(macro);
        macro = macro with { Name = macro.Name.Trim() };

        var previous = inner.Find(macro.Name);
        if (previous == macro) return;

        inner.Store(macro);
        history.Push(new DelegateAction(
            description,
            () => inner.Store(macro),
            () => Restore(macro.Name, previous)));
    }

    public bool Rename(string name, DocumentMacro renamed)
    {
        ArgumentNullException.ThrowIfNull(renamed);
        renamed = renamed with { Name = renamed.Name.Trim() };
        if (inner.Find(name) is not { } previous) return false;

        var replaced = string.Equals(previous.Name, renamed.Name, StringComparison.OrdinalIgnoreCase) ? null : inner.Find(renamed.Name);
        inner.Rename(previous.Name, renamed);
        var rebound = Rebind(previous.Name, renamed.Name);
        history.Push(new DelegateAction(
            description,
            () =>
            {
                inner.Rename(previous.Name, renamed);
                rebound = Rebind(previous.Name, renamed.Name);
            },
            () =>
            {
                rebound?.Invoke();
                inner.Rename(renamed.Name, previous);
                if (replaced is not null) inner.Store(replaced);
            }));
        return true;
    }

    public bool Remove(string name)
    {
        if (inner.Find(name) is not { } previous) return false;

        inner.Remove(name);
        history.Push(new DelegateAction(
            description,
            () => inner.Remove(name),
            () => inner.Store(previous)));
        return true;
    }

    public event EventHandler? Changed
    {
        add => inner.Changed += value;
        remove => inner.Changed -= value;
    }

    private Action? Rebind(string from, string to) =>
        string.Equals(from, to, StringComparison.Ordinal) ? null : references?.Rename(from, to);

    private void Restore(string name, DocumentMacro? previous)
    {
        if (previous is null) inner.Remove(name);
        else inner.Store(previous);
    }
}
