using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ShortcutEditorEscapeTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-shortcut-escape-" + Guid.NewGuid().ToString("N"));

    public ShortcutEditorEscapeTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private static void Escape(Interactive target)
    {
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = target });
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Escape_in_a_key_capture_box_stays_and_elsewhere_closes_the_editor() => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var view = new ShortcutEditorView(ModuleKind.Sheets, provider.GetRequiredService<ShortcutEditorServices>());
        var host = new DialogHost();
        var window = new Window { Width = 1100, Height = 760, Content = host };
        window.Show();
        var shown = host.ShowAsync(view, new DialogOptions { TitleKey = "x" });
        Dispatcher.UIThread.RunJobs();
        Assert.False(shown.IsFaulted, shown.Exception?.ToString());
        Assert.True(host.IsDialogOpen);
        Assert.True(view.KeepsEscape(view.GetVisualDescendants().OfType<KeyCaptureBox>().First()));

        Escape(view.GetVisualDescendants().OfType<KeyCaptureBox>().First());
        Assert.True(host.IsDialogOpen);

        Escape(view);
        Assert.False(host.IsDialogOpen);
        window.Close();
    }, CancellationToken.None);
}
