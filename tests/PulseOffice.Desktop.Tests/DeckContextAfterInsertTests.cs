using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DeckContextAfterInsertTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task An_inserted_table_shows_its_kind_without_a_click() =>
        _session.Dispatch(async () =>
        {
            var dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-deckkind-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, dataHome);
            var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
                .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
            var registry = new ShellComposition(provider).Compose();
            var primary = provider.GetRequiredService<ShellWindow>();
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            var executor = provider.GetRequiredService<CommandExecutor>();
            try
            {
                primary.Show();
                await executor.ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
                Dispatcher.UIThread.RunJobs();
                Assert.False(workspace.Context.Selection.HasFlag(SelectionKind.Table));

                await executor.ExecuteAsync(registry.Find(new CommandId("deck.insert.table"))!, workspace.Context with { Argument = new RibbonTableSize(2, 2) });
                Dispatcher.UIThread.RunJobs();

                Assert.True(workspace.Context.Selection.HasFlag(SelectionKind.Table));
            }
            finally
            {
                foreach (var document in workspace.Documents.ToList()) workspace.Close(document);
                Dispatcher.UIThread.RunJobs();
                primary.Close();
                Dispatcher.UIThread.RunJobs();
                await provider.DisposeAsync();
                Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
                if (Directory.Exists(dataHome)) Directory.Delete(dataHome, recursive: true);
            }
        }, CancellationToken.None);
}
