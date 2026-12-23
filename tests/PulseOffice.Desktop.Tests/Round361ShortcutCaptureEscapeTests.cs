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
public sealed class Round361ShortcutCaptureEscapeTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-r361-capture-" + Guid.NewGuid().ToString("N"));

    public Round361ShortcutCaptureEscapeTests(HeadlessDesktopSession headless)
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
    public Task Escape_in_the_capture_box_ends_the_capture_and_a_second_escape_closes_the_editor() => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        provider.GetRequiredService<PulseOffice.UI.Commands.CommandRegistry>().Register(new PulseOffice.UI.Commands.CommandDefinition
        {
            Id = new PulseOffice.UI.Commands.CommandId("ledger.test.capture"),
            Module = ModuleKind.Sheets,
            MenuPath = "file",
            DefaultGesture = "Ctrl+Alt+J",
            Surface = PulseOffice.UI.Commands.CommandSurface.Advanced,
            Execute = (_, _) => Task.CompletedTask,
        });
        var view = new ShortcutEditorView(ModuleKind.Sheets, provider.GetRequiredService<ShortcutEditorServices>());
        var host = new DialogHost();
        var window = new Window { Width = 1100, Height = 760, Content = host };
        window.Show();
        _ = host.ShowAsync(view, new DialogOptions { TitleKey = "x" });
        Dispatcher.UIThread.RunJobs();
        view.GetVisualDescendants().OfType<ListBox>().First(list => list.ItemCount > 0).SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        var box = view.GetVisualDescendants().OfType<KeyCaptureBox>().First(candidate => candidate.IsEffectivelyVisible);
        box.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.True(box.IsFocused);

        Escape(box);
        Assert.False(box.IsFocused);
        Assert.True(host.IsDialogOpen);

        Escape(view);
        Assert.False(host.IsDialogOpen);
        window.Close();
    }, CancellationToken.None);
}
