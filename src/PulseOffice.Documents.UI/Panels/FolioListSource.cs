using PulseOffice.Document.Commands;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Documents.UI.Panels;

public abstract class FolioListSource : IListPanelSource
{
    private readonly IActiveFolioContext _context;
    private FolioEditor? _seen;

    protected FolioListSource(IActiveFolioContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Follow(Editor);
        _context.Changed += (_, _) =>
        {
            if (ReferenceEquals(_seen, Editor)) return;
            Follow(Editor);
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Changed;

    public event EventHandler? ActionsChanged;

    private void Follow(FolioEditor? editor)
    {
        if (_seen is not null) _seen.Changed -= OnEditorChanged;
        _seen = editor;
        if (_seen is not null) _seen.Changed += OnEditorChanged;
    }

    private void OnEditorChanged(object? sender, EventArgs e) => ActionsChanged?.Invoke(this, EventArgs.Empty);

    protected FolioEditor? Editor => _context.Target?.Editor;

    public abstract string Name { get; }

    public abstract string EmptyText { get; }

    public virtual string? Hint => null;

    public virtual string? DefaultAction => null;

    public abstract IReadOnlyList<ListPanelAction> Actions { get; }

    public UndoStack? History => Editor?.History;

    public IReadOnlyList<ListPanelRow> Rows() => Editor is { } editor ? Rows(editor) : [];

    public bool CanAct(string action, ListPanelRow? row) => Editor is { } editor && CanAct(editor, action, row);

    public Task ActAsync(string action, ListPanelRow? row, CancellationToken ct) =>
        Editor is { } editor ? ActAsync(editor, action, row, ct) : Task.CompletedTask;

    public void GoTo(ListPanelRow row)
    {
        if (Editor is { } editor) GoTo(editor, row);
    }

    protected abstract IReadOnlyList<ListPanelRow> Rows(FolioEditor editor);

    protected virtual bool CanAct(FolioEditor editor, string action, ListPanelRow? row) => !editor.ReadOnly();

    protected abstract Task ActAsync(FolioEditor editor, string action, ListPanelRow? row, CancellationToken ct);

    protected abstract void GoTo(FolioEditor editor, ListPanelRow row);

    protected void Raise() => Changed?.Invoke(this, EventArgs.Empty);

    protected void Reveal(FolioEditor editor, string paragraphId)
    {
        var at = new DocumentPosition(paragraphId, 0);
        editor.Select(at, at);
    }
}
