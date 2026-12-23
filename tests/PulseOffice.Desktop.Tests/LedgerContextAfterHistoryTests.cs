using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Commands;
using PulseOffice.Settings;
using PulseOffice.Sheets;
using PulseOffice.Shell;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LedgerContextAfterHistoryTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task A_table_defined_under_the_cursor_shows_its_kind_without_a_move() =>
        _session.Dispatch(async () =>
        {
            var dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-kind-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, dataHome);
            var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
                .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
            var registry = new ShellComposition(provider).Compose();
            var primary = provider.GetRequiredService<ShellWindow>();
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            var executor = provider.GetRequiredService<CommandExecutor>();
            var context = provider.GetRequiredService<IActiveSheetContext>();
            try
            {
                primary.Show();
                await executor.ExecuteAsync(registry.Find(new CommandId("shell.file.new.sheets"))!, workspace.Context);
                Dispatcher.UIThread.RunJobs();
                Assert.False(workspace.Context.Selection.HasFlag(SelectionKind.Table));

                var table = new DatabaseRange { Name = "T", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(3, 2)), HasHeader = true };
                context.Workbook!.DatabaseRanges.Define(table);
                context.History!.Push(new DelegateAction("define", () => context.Workbook.DatabaseRanges.Define(table), () => context.Workbook.DatabaseRanges.Remove("T")));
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
