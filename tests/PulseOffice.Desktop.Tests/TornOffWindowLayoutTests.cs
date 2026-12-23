using PulseOffice.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class TornOffWindowLayoutTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task A_view_moved_to_a_new_window_leaves_no_pending_layout_in_the_old_one() => _session.Dispatch(async () =>
    {
        var dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-torn-layout-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, dataHome);
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var primary = provider.GetRequiredService<ShellWindow>();
        var host = provider.GetRequiredService<IShellWindowHost>();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var executor = provider.GetRequiredService<CommandExecutor>();
        ShellWindow? second = null;
        try
        {
            primary.Show();
            foreach (var id in new[] { "shell.file.new.sheets", "shell.file.new.documents", "shell.file.new.presentations" })
            {
                await executor.ExecuteAsync(registry.Find(new CommandId(id))!, workspace.Context);
                Dispatcher.UIThread.RunJobs();
            }

            var folio = primary.Workspace.Documents[1];
            primary.Workspace.Activate(folio);
            primary.UpdateLayout();
            folio.View.InvalidateArrange();

            second = Assert.IsType<ShellWindow>(host.TearOff(folio, new PixelPoint(40, 40)));
            second.InvalidateMeasure();
            primary.UpdateLayout();
            second.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            foreach (var window in new[] { primary, second })
            {
                Assert.True(Shown<RibbonView>(window));
                Assert.True(Shown<DocumentTabsView>(window));
                Assert.True(Shown<StatusBarView>(window));
                Assert.True(Shown<TitleBar>(window));
            }

            second.Close();
            Dispatcher.UIThread.RunJobs();
            Assert.DoesNotContain(second, host.Windows);
            second = null;
        }
        finally
        {
            foreach (var document in workspace.Documents.ToList()) workspace.Close(document);
            Dispatcher.UIThread.RunJobs();
            second?.Close();
            primary.Close();
            Dispatcher.UIThread.RunJobs();
            await provider.DisposeAsync();
            Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
            if (Directory.Exists(dataHome)) Directory.Delete(dataHome, recursive: true);
        }
    }, CancellationToken.None);

    private static bool Shown<T>(Window window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Any(control => control.IsEffectivelyVisible && control.Bounds.Width > 0);
}
