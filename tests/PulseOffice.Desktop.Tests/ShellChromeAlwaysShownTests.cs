using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ShellChromeAlwaysShownTests : IDisposable
{
    private readonly UiThreadSession Session;

    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-chrome-" + Guid.NewGuid().ToString("N"));

    public ShellChromeAlwaysShownTests(HeadlessDesktopSession headless)
    {
        Session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    [Fact]
    public Task An_old_settings_file_that_hides_them_leaves_ribbon_status_bar_and_tabs_shown_in_a_short_window() => Session.Dispatch(async () =>
    {
        var file = new UserDataPaths().SettingsFile;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, """
            {"interface.ribbonVisible": false, "interface.ribbonCollapsed": true,
             "interface.statusBarVisible": false, "interface.documentTabsVisible": false}
            """);
        await using var provider = ServiceConfiguration.Register(Avalonia.Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Width = 900;
        window.Height = 420;
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.sheets"))!, workspace.Context);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(Shown<RibbonView>(window));
        Assert.True(Shown<RibbonGroupsPanel>(window));
        Assert.True(Shown<StatusBarView>(window));
        Assert.True(Shown<DocumentTabsView>(window));
        Assert.DoesNotContain(registry.All, command => command.Id.Value is "shell.view.statusBar" or "shell.view.collapseRibbon" or "shell.view.toolbars");
        window.Close();
    }, CancellationToken.None);

    private static bool Shown<T>(Window window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Any(control => control.IsEffectivelyVisible && control.Bounds.Height > 0);
}
