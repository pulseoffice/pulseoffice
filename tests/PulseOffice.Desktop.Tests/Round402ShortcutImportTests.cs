using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Settings;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round402ShortcutImportTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "round402-shortcuts-" + Guid.NewGuid().ToString("N"));

    public Round402ShortcutImportTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class OneFile(string name, string text) : IFileDialogService
    {
        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
            Task.FromResult<ChosenFile?>(new ChosenFile(name, name)
            {
                OpenRead = _ => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(text))),
                OpenWrite = _ => Task.FromResult<Stream>(new MemoryStream()),
            });

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
            Task.FromResult<ChosenFile?>(null);
    }

    private Task<bool> ImportShows(string name, string text, Func<ITextCatalog, string> expected) => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        provider.GetRequiredService<PulseOffice.UI.Commands.CommandRegistry>().Register(new PulseOffice.UI.Commands.CommandDefinition
        {
            Id = new PulseOffice.UI.Commands.CommandId("ledger.test.import"),
            Module = ModuleKind.Sheets,
            MenuPath = "file",
            Surface = PulseOffice.UI.Commands.CommandSurface.Advanced,
            Execute = (_, _) => Task.CompletedTask,
        });
        var services = provider.GetRequiredService<ShortcutEditorServices>() with { FileDialogs = new OneFile(name, text) };
        var view = new ShortcutEditorView(ModuleKind.Sheets, services);
        var host = new DialogHost();
        var window = new Window { Width = 1100, Height = 760, Content = host };
        window.Show();
        _ = host.ShowAsync(view, new DialogOptions { TitleKey = "x" });
        Dispatcher.UIThread.RunJobs();

        var label = provider.GetRequiredService<ITextCatalog>()["shortcuts.editor.import"];
        var import = window.GetVisualDescendants().OfType<Button>().First(button => Equals(button.Content, label));
        import.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (var turn = 0; turn < 20; turn++) Dispatcher.UIThread.RunJobs();

        var message = expected(provider.GetRequiredService<ITextCatalog>());
        var shown = view.GetVisualDescendants().OfType<TextBlock>().Any(block => block.IsEffectivelyVisible && block.Text?.StartsWith(message, StringComparison.Ordinal) == true);
        window.Close();
        return shown;
    }, CancellationToken.None);

    [Fact]
    public async Task A_file_with_a_duplicate_key_is_refused_with_a_visible_message()
    {
        var shown = await ImportShows("dup.json",
            "{\"format\":\"pulseoffice-shortcuts\",\"version\":1,\"bindings\":{\"shell.file.save\":\"Ctrl+Alt+F9\",\"shell.file.save\":\"Ctrl+Alt+F10\"}}",
            texts => texts.Format("shortcuts.editor.importInvalid", "dup.json"));

        Assert.True(shown);
    }

    [Fact]
    public async Task The_import_result_is_visible_while_no_command_is_selected()
    {
        var shown = await ImportShows("ok.json",
            "{\"format\":\"pulseoffice-shortcuts\",\"version\":1,\"bindings\":{\"ledger.test.import\":\"Ctrl+Alt+F11\"}}",
            texts => texts.Format("shortcuts.editor.imported", 1, 1));

        Assert.True(shown);
    }
}
