using Avalonia.Controls;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.References;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round345WorkSessionRecorderTests
{
    private sealed class NoDialogs : IDialogService, IDialogCollapse
    {
        public bool IsDialogOpen => false;
        public bool IsCollapsed => false;
        public string? TopDialogTitle => null;

        public event EventHandler? CollapsedChanged { add { } remove { } }

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult<TResult?>(default);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }

        public IDisposable Collapse(Control bar, Action interrupted) => throw new NotSupportedException();
    }

    private sealed class Store : IWorkSessionStore
    {
        public IReadOnlyList<string> Last => [.. LastWindows.SelectMany(window => window)];
        public IReadOnlyList<IReadOnlyList<string>> LastWindows { get; private set; } = [];
        public IReadOnlyList<WorkSession> Named => [];
        public void RememberLast(IReadOnlyList<IReadOnlyList<string>> windows) => LastWindows = windows;
        public void Save(WorkSession session) { }
        public bool Delete(string name) => false;
    }

    [Fact]
    public void The_last_session_follows_the_open_documents_until_quit()
    {
        var workspace = new DocumentWorkspace();
        var dialogs = new NoDialogs();
        var focus = new ShellWindowFocus(new ShellWindowScope(workspace, dialogs, dialogs));
        var store = new Store();
        var recorder = new LiveWorkSessionRecorder(focus, new WindowOpenDocumentPaths(focus), store);
        recorder.Start();

        var report = new OpenDocument(ModuleKind.Documents, "report", new Panel(), new PulseOffice.Document.Commands.UndoStack());
        report.RestoreLocation("/tmp/report.odt");
        workspace.Open(report);
        Assert.Equal(["/tmp/report.odt"], store.Last);

        recorder.Stop();
        workspace.Close(report);
        Assert.Equal(["/tmp/report.odt"], store.Last);
    }
}
