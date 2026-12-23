using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.Editor;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public class Round365MacroCommandTests(HeadlessDesktopSession headless)
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, StaleMenuContextTests.Inert>();

    private sealed class Dialogs(int open) : IDialogService, IOpenDialogCount
    {
        public bool IsDialogOpen => open > 0;

        public int OpenDialogCount => open;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) => Task.FromResult<TResult?>(default);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }
    }

    private sealed record Scene(ScriptCommands Commands, List<string> Ran);

    private static Scene Build(int openDialogs, int editors)
    {
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Sheets, "Book", new Panel(), new UndoStack()));
        var registry = new CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>());
        var ran = new List<string>();
        foreach (var id in new[] { "ledger.format.bold", "folio.insert.pageBreak", "shell.window.nextDocument", "shell.help.checkUpdates", "ledger.object.openPackaged" })
            registry.Register(new CommandDefinition { Id = new CommandId(id), ReachesOutsideDocument = id.EndsWith(".openPackaged", StringComparison.Ordinal), Execute = (_, _) => { ran.Add(id); return Task.CompletedTask; } });
        var executor = new CommandExecutor(
            Fake<IStatusBarService>(), Fake<PulseOffice.UI.Controls.Notifications.INotificationHistory>(),
            registry, Fake<PulseOffice.Localization.ITextCatalog>(), Fake<ICommandRecorder>(), new CommandEffectChecks([]), workspace,
            NullLogger<CommandExecutor>.Instance);
        var sessions = new MacroEditorSessions();
        for (var i = 0; i < editors; i++) sessions.Enter();
        return new Scene(new ScriptCommands(registry, () => executor, workspace, new ScriptableCommandPolicy(), new Dialogs(openDialogs), sessions, new PulseOffice.UI.Controls.Services.AutomationStartedCommands(), Fake<PulseOffice.Localization.ITextCatalog>()), ran);
    }

    [Theory]
    [InlineData("shell.window.nextDocument")]
    [InlineData("shell.help.checkUpdates")]
    [InlineData("ledger.object.openPackaged")]
    [InlineData("folio.insert.pageBreak")]
    public Task A_macro_cannot_run_window_network_process_or_other_module_commands(string id) => headless.Session.Dispatch(() =>
    {
        var scene = Build(0, 0);
        Assert.Throws<InvalidOperationException>(() => scene.Commands.Run(ModuleKind.Sheets, id));
        Assert.Empty(scene.Ran);
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_content_command_of_the_host_document_runs() => headless.Session.Dispatch(() =>
    {
        var scene = Build(1, 1);
        Assert.True(scene.Commands.Run(ModuleKind.Sheets, "ledger.format.bold"));
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task No_command_runs_when_the_active_document_is_not_the_host_or_a_dialog_is_open() => headless.Session.Dispatch(() =>
    {
        Assert.Throws<InvalidOperationException>(() => Build(0, 0).Commands.Run(ModuleKind.Documents, "folio.insert.pageBreak"));
        Assert.Throws<InvalidOperationException>(() => Build(2, 1).Commands.Run(ModuleKind.Sheets, "ledger.format.bold"));
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);
}
