using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public class Round373RecordedUndoTests(HeadlessDesktopSession headless)
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, StaleMenuContextTests.Inert>();

    [Fact]
    public Task An_undo_during_recording_is_recorded() => headless.Session.Dispatch(async () =>
    {
        var workspace = new DocumentWorkspace();
        var history = new UndoStack();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "Testo", new Panel(), history));
        var recorder = new CommandRecorder(new ScriptableCommandPolicy(), workspace);
        var executor = new CommandExecutor(
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), Fake<PulseOffice.UI.Controls.Notifications.INotificationHistory>(),
            new CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>()), Fake<PulseOffice.Localization.ITextCatalog>(), recorder,
            new CommandEffectChecks([]), workspace, NullLogger<CommandExecutor>.Instance);
        var bold = new CommandDefinition { Id = new CommandId("folio.format.bold"), Execute = (_, _) => { history.Push(new DelegateAction("b", () => { }, () => { })); return Task.CompletedTask; } };
        var undo = new CommandDefinition { Id = new CommandId("shell.edit.undo"), Execute = (_, _) => { history.Undo(); return Task.CompletedTask; } };
        recorder.Start();

        await executor.ExecuteAsync(bold, workspace.Context);
        await executor.ExecuteAsync(undo, workspace.Context);

        Assert.Equal(["folio.format.bold", "shell.edit.undo"], recorder.Stop().Commands.Select(command => command.Value));
        Assert.Same(bold, executor.LastRepeatable);
    }, TestContext.Current.CancellationToken);
}
