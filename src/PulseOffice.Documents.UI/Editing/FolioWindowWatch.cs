using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.UI.Editing;

internal sealed class FolioWindowWatch
{
    private readonly IActiveFolioContext _context;
    private readonly Action<FolioWindowTarget> _write;
    private readonly bool _outsideHistory;
    private readonly HashSet<FolioEditor> _watched = [];

    public FolioWindowWatch(IActiveFolioContext context, Action<FolioWindowTarget> write, bool outsideHistory)
    {
        _context = context;
        _write = write;
        _outsideHistory = outsideHistory;
        context.Changed += (_, _) => Refresh();
        context.WindowChanged += (_, _) => Refresh();
    }

    public void Refresh()
    {
        var windows = _context.Windows;
        var editors = windows.Select(window => window.Target?.Editor).OfType<FolioEditor>().ToHashSet();
        foreach (var gone in _watched.Except(editors).ToList()) Unwatch(gone);
        foreach (var added in editors.Except(_watched).ToList()) Watch(added);
        foreach (var window in windows.OrderBy(window => window.Target is not null)) _write(window);
    }

    private void Watch(FolioEditor editor)
    {
        _watched.Add(editor);
        editor.Changed += OnEditorChanged;
        if (_outsideHistory) editor.History.ChangedOutsideHistory += OnEditorChanged;
    }

    private void Unwatch(FolioEditor editor)
    {
        _watched.Remove(editor);
        editor.Changed -= OnEditorChanged;
        if (_outsideHistory) editor.History.ChangedOutsideHistory -= OnEditorChanged;
    }

    private void OnEditorChanged(object? sender, EventArgs e)
    {
        foreach (var window in _context.Windows)
            if (ReferenceEquals(window.Target?.Editor, sender)) _write(window);
    }
}
