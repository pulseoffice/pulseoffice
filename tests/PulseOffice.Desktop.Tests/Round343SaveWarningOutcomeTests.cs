using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public class Round343SaveWarningOutcomeTests(HeadlessDesktopSession headless)
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, StaleMenuContextTests.Inert>();

    [Fact]
    public Task A_warning_raised_by_a_command_that_succeeded_is_not_a_refusal() => headless.Session.Dispatch(async () =>
    {
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "Testo", new Panel(), new UndoStack()));
        var history = new NotificationHistory(TimeProvider.System);
        var executor = new CommandExecutor(
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), history,
            new CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>()), Fake<PulseOffice.Localization.ITextCatalog>(), Fake<ICommandRecorder>(),
            new CommandEffectChecks([]), workspace, NullLogger<CommandExecutor>.Instance);
        var saved = new CommandDefinition
        {
            Id = new CommandId("shell.file.saveAs"),
            Execute = (_, _) => { history.Record(new Notification("saved, one feature lost", NotificationSeverity.Warning) { Succeeded = true }); return Task.CompletedTask; },
        };
        var refused = new CommandDefinition
        {
            Id = new CommandId("folio.format.italic"),
            Execute = (_, _) => { history.Record(new Notification("protected", NotificationSeverity.Error)); return Task.CompletedTask; },
        };

        Assert.Equal(CommandOutcomeKind.Ran, (await executor.ExecuteAsync(saved, workspace.Context)).Kind);
        Assert.Equal(CommandOutcomeKind.Refused, (await executor.ExecuteAsync(refused, workspace.Context)).Kind);
    }, TestContext.Current.CancellationToken);
}
