namespace PulseOffice.Shell;

public interface IWorkSessionRecorder
{
    void Start();

    void Stop();
}

public sealed class LiveWorkSessionRecorder(IShellWindowFocus focus, IOpenDocumentPaths open, IWorkSessionStore store) : IWorkSessionRecorder
{
    private readonly HashSet<IDocumentWorkspace> _watched = [];
    private IReadOnlyList<IReadOnlyList<string>> _recorded = [];
    private bool _started;

    public void Start()
    {
        if (_started) return;
        _started = true;
        if (_watched.Count > 0)
        {
            Record();
            return;
        }
        _recorded = store.LastWindows;
        focus.Entered += (_, scope) => Watch(scope.Workspace);
        focus.Left += (_, scope) => Forget(scope.Workspace);
        foreach (var scope in focus.Scopes) Watch(scope.Workspace);
        Record();
    }

    public void Stop() => _started = false;

    private void Watch(IDocumentWorkspace workspace)
    {
        if (!_watched.Add(workspace)) return;
        workspace.DocumentOpened += OnChanged;
        workspace.DocumentClosed += OnChanged;
        workspace.ActiveUpdated += OnChanged;
        Record();
    }

    private void Forget(IDocumentWorkspace workspace)
    {
        if (!_watched.Remove(workspace)) return;
        workspace.DocumentOpened -= OnChanged;
        workspace.DocumentClosed -= OnChanged;
        workspace.ActiveUpdated -= OnChanged;
        Record();
    }

    private void OnChanged(object? sender, OpenDocument document) => Record();

    private void Record()
    {
        if (!_started) return;
        var windows = open.ByWindow();
        if (windows.Count == _recorded.Count && windows.Zip(_recorded).All(pair => pair.First.SequenceEqual(pair.Second, StringComparer.Ordinal))) return;
        _recorded = windows;
        store.RememberLast(windows);
    }
}
