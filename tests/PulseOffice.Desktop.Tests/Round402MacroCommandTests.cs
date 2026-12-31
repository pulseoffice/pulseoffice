using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Forms;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round402MacroCommandTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "round402-macros-" + Guid.NewGuid().ToString("N"));

    public Round402MacroCommandTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        PulseOffice.Testing.TestDataHome.Restore();
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private Task Run(string module, Func<ServiceProvider, CommandRegistry, Task> body) => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(
                registry.Find(new CommandId($"shell.file.new.{module}"))!, provider.GetRequiredService<IDocumentWorkspace>().Context);
            Dispatcher.UIThread.RunJobs();
            await body(provider, registry);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Fact]
    public Task Every_module_has_a_run_macro_command_assignable_to_a_key() => Run("sheets", (_, registry) =>
    {
        foreach (var id in new[] { "ledger.macro.run", "folio.macro.run", "deck.macro.run" })
            Assert.Equal("Alt+F8", registry.Find(new CommandId(id))?.DefaultGesture);
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_document_macro_is_found_by_name_in_the_command_palette() => Run("sheets", (provider, _) =>
    {
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        ((IMacroDocument)workspace.Active!.Model!).Macros.Store(new DocumentMacro("Scrivi", MacroLanguage.JavaScript, "1"));

        var found = provider.GetRequiredService<PulseOffice.Shell.ICommandPaletteSource>().Sections("Scrivi", workspace.Context)
            .SelectMany(section => section.Items);

        Assert.Contains(found, item => item.Command.Id.Value == "ledger.macro.run.Scrivi");
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_macro_runs_by_its_own_shortcut_which_stays_in_the_settings_and_not_in_the_document() => Run("sheets", (provider, registry) =>
    {
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var library = ((IMacroDocument)workspace.Active!.Model!).Macros;
        library.Store(new DocumentMacro("Scrivi", MacroLanguage.JavaScript, "1"));
        var catalog = provider.GetRequiredService<PulseOffice.UI.Commands.Shortcuts.IShortcutCatalog>();
        var customization = provider.GetRequiredService<PulseOffice.UI.Commands.Shortcuts.IShortcutCustomization>();
        const string id = "ledger.macro.run.Scrivi";
        const string gesture = "Ctrl+Alt+Shift+K";

        Assert.Contains(catalog.Entries(), entry => entry.Id == id && entry.IsMacro && entry.Gesture is null);
        Assert.Empty(customization.Apply(new Dictionary<string, string?> { [id] = gesture }));
        Assert.Contains(gesture, registry.ActiveGestures(workspace.Context).Keys);
        Assert.Contains(id, File.ReadAllText(provider.GetRequiredService<IUserDataPaths>().Configuration("shortcuts.json")), StringComparison.Ordinal);

        library.Remove("Scrivi");
        Assert.DoesNotContain(gesture, registry.ActiveGestures(workspace.Context).Keys);
        Assert.Contains(catalog.Entries(), entry => entry.Id == id && entry.Gesture == gesture);

        Assert.Empty(customization.Apply(new Dictionary<string, string?> { [id] = null }));
        Assert.DoesNotContain(catalog.Entries(), entry => entry.Id == id);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_macro_editor_assigns_moves_and_removes_the_shortcut_of_the_open_macro() => Run("sheets", (provider, _) =>
    {
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var library = ((IMacroDocument)workspace.Active!.Model!).Macros;
        library.Store(new DocumentMacro("Scrivi", MacroLanguage.JavaScript, "1"));
        var shortcuts = provider.GetRequiredService<PulseOffice.Scripting.Editor.IMacroShortcuts>();
        var module = PulseOffice.Foundation.Modules.ModuleKind.Sheets;
        var field = shortcuts.Field(module);
        field.Show("Scrivi");
        var box = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(field.View).OfType<PulseOffice.UI.Controls.Shortcuts.KeyCaptureBox>().Single();
        void Click(string key) => Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(field.View).OfType<Avalonia.Controls.Button>()
            .Single(button => Equals(button.Content, provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()[key]))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));

        box.Capture(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Parse("Ctrl+Alt+Shift+K")!.Value);
        Assert.NotNull(shortcuts.GestureOf(module, "Scrivi"));

        library.Rename("Scrivi", new DocumentMacro("Firma", MacroLanguage.JavaScript, "1"));
        field.Follow("Scrivi", "Firma");
        field.Show("Firma");
        Assert.NotNull(shortcuts.GestureOf(module, "Firma"));
        Assert.Null(shortcuts.GestureOf(module, "Scrivi"));

        library.Store(new DocumentMacro("Altra", MacroLanguage.JavaScript, "1"));
        field.Show("Altra");
        box.Capture(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Parse("Ctrl+Alt+Shift+K")!.Value);
        Assert.Null(shortcuts.GestureOf(module, "Altra"));
        Click("shortcuts.editor.reassign");
        Assert.NotNull(shortcuts.GestureOf(module, "Altra"));
        Assert.Null(shortcuts.GestureOf(module, "Firma"));

        Click("shortcuts.editor.remove");
        Assert.Null(shortcuts.GestureOf(module, "Altra"));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Folio_object_and_field_commands_name_what_they_need() => Run("documents", (provider, registry) =>
    {
        var context = provider.GetRequiredService<IDocumentWorkspace>().Context;

        Assert.Equal("palette.unavailable.noObjects", registry.Find(new CommandId("folio.object.selectNext"))!.UnavailableReasonKeyWhen!(context));
        Assert.Equal("palette.unavailable.needsField", registry.Find(new CommandId("folio.tools.updateField"))!.UnavailableReasonKeyWhen!(context));
        return Task.CompletedTask;
    });
}
