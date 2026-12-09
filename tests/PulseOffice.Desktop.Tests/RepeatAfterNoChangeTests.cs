using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public class RepeatAfterNoChangeTests(HeadlessDesktopSession headless)
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, StaleMenuContextTests.Inert>();

    [Fact]
    public Task A_command_that_changed_nothing_does_not_become_the_repeatable_one() => headless.Session.Dispatch(async () =>
    {
        var workspace = new DocumentWorkspace();
        var history = new UndoStack();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "Testo", new Panel(), history));
        var registry = new CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>());
        var executor = new CommandExecutor(
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), Fake<PulseOffice.UI.Controls.Notifications.INotificationHistory>(),
            registry, Fake<PulseOffice.Localization.ITextCatalog>(), Fake<ICommandRecorder>(), new CommandEffectChecks([]), workspace,
            NullLogger<CommandExecutor>.Instance);
        var edit = new CommandDefinition { Id = new CommandId("folio.format.bold"), Execute = (_, _) => { history.Push(new DelegateAction("b", () => { }, () => { })); return Task.CompletedTask; } };
        var cancelled = new CommandDefinition { Id = new CommandId("folio.image.crop"), Execute = (_, _) => Task.CompletedTask };

        await executor.ExecuteAsync(edit, workspace.Context);
        await executor.ExecuteAsync(cancelled, workspace.Context);

        Assert.Same(edit, executor.LastRepeatable);
    }, TestContext.Current.CancellationToken);
}
