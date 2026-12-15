using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Loading;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class DocumentPlaceholderTests : IDisposable
{
    private readonly DocumentWorkspace _workspace = new();
    private readonly NotificationCenter _notifications = new(TimeProvider.System);
    private readonly StatusBarService _status;
    private readonly WorkspaceDocumentLoadIndicator _indicator;
    private readonly RecordingLoadingSurfaces _surfaces = new();

    public DocumentPlaceholderTests()
    {
        _status = new StatusBarService(TimeProvider.System, _notifications, new NotificationHistory(TimeProvider.System));
        _indicator = new WorkspaceDocumentLoadIndicator(_status, _workspace, _surfaces, new FakeTextCatalog(), new DocumentLoadStageWeights());
    }

    public void Dispose() => _notifications.Dispose();

    private static OpenDocument Ready(string title) =>
        new(ModuleKind.Documents, title, new Avalonia.Controls.Panel(), new UndoStack()) { Model = new object() };

    [Fact]
    public void Opening_shows_an_active_loading_tab_whose_module_commands_are_disabled_and_no_status_bar_bar()
    {
        using var session = _indicator.BeginOpen(ModuleKind.Documents, "lungo.odt", CancellationToken.None);

        var placeholder = Assert.Single(_workspace.Documents);
        Assert.Same(placeholder, _workspace.Active);
        Assert.True(placeholder.IsLoading);
        Assert.Equal("lungo", placeholder.Title);
        Assert.True(_workspace.Context.IsLoading);
        Assert.False(_workspace.Context.HasDocument);
        Assert.Empty(_status.Activities);
        var moduleCommand = new CommandDefinition { Id = new CommandId("folio.test"), Module = ModuleKind.Documents, Execute = (_, _) => Task.CompletedTask };
        var shellCommand = new CommandDefinition { Id = new CommandId("shell.test"), Module = ModuleKind.Shell, Execute = (_, _) => Task.CompletedTask };
        Assert.False(moduleCommand.IsEnabled(_workspace.Context));
        Assert.True(shellCommand.IsEnabled(_workspace.Context));
    }

    [Fact]
    public void Progress_moves_the_placeholder_bar_through_the_stages()
    {
        using var session = _indicator.BeginOpen(ModuleKind.Sheets, "grande.ods", CancellationToken.None);

        session.Stage(DocumentLoadStage.Parsing).Report(0.5);

        Assert.Equal(0.45, _surfaces.Last!.Progress, 3);
        Assert.False(string.IsNullOrEmpty(_surfaces.Last.Stage));
        Assert.Same(_surfaces.Last.View, session.Placeholder.View);
    }

    [Fact]
    public void Presenting_replaces_the_placeholder_in_place_and_activates_the_document()
    {
        var before = Ready("prima");
        _workspace.Open(before);
        var after = Ready("dopo");
        _workspace.Open(after);
        using var session = _indicator.BeginOpen(ModuleKind.Documents, "lungo.odt", CancellationToken.None);
        _workspace.Move(session.Placeholder, 1);
        var loaded = Ready("lungo");

        session.Present(loaded);

        Assert.Equal([before, loaded, after], _workspace.Documents);
        Assert.Same(loaded, _workspace.Active);
        Assert.False(session.Token.IsCancellationRequested);
        Assert.True(_workspace.Context.HasDocument);
    }

    [Fact]
    public void A_placeholder_left_in_the_background_does_not_take_focus_when_ready()
    {
        using var session = _indicator.BeginOpen(ModuleKind.Documents, "lungo.odt", CancellationToken.None);
        var other = Ready("altro");
        _workspace.Open(other);

        session.Present(Ready("lungo"));

        Assert.Same(other, _workspace.Active);
        Assert.Equal(2, _workspace.Documents.Count);
    }

    [Fact]
    public void Closing_the_loading_tab_cancels_the_load()
    {
        var session = _indicator.BeginOpen(ModuleKind.Presentations, "lungo.odp", CancellationToken.None);

        _workspace.Close(session.Placeholder);

        Assert.True(session.Token.IsCancellationRequested);
        session.Dispose();
        Assert.Empty(_workspace.Documents);
    }

    [Fact]
    public void The_cancel_button_cancels_and_a_failed_load_removes_the_placeholder()
    {
        var session = _indicator.BeginOpen(ModuleKind.Documents, "rotto.docx", CancellationToken.None);

        _surfaces.Last!.Cancel();

        Assert.True(session.Token.IsCancellationRequested);
        session.Dispose();
        Assert.Empty(_workspace.Documents);
        Assert.Null(_workspace.Active);
        Assert.False(_workspace.Context.IsLoading);
    }
}
