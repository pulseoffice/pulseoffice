using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round382SheetCursorSwitchTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-cursor-" + Guid.NewGuid().ToString("N"));

    public Round382SheetCursorSwitchTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    [Fact]
    public Task Each_sheet_keeps_its_own_selection_across_switches() => _session.Dispatch(async () =>
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        await using var _ = provider;
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.sheets"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            var sheet = provider.GetRequiredService<IActiveSheetContext>();
            var first = sheet.Workbook!.Sheets[0];
            var second = sheet.Workbook.AddSheet("Two");
            var a19 = CellRange.Single(new CellAddress(18, 0));
            var z200 = CellRange.Single(new CellAddress(199, 25));

            sheet.SelectRange(a19);
            sheet.SelectSheet(1);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(CellRange.Single(CellAddress.First), sheet.Selection);
            sheet.SelectRange(z200);
            sheet.SelectSheet(0);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(a19, sheet.Selection);
            Assert.Equal(new CellAddress(18, 0), first.Cursor.Active);
            Assert.Equal(new CellAddress(199, 25), second.Cursor.Active);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
