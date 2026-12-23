using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Scripting.JavaScript;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round369MacroFileAccessTests(HeadlessDesktopSession headless)
{
    private static readonly string[] ReachingOutside =
    [
        "deck.insert.photoAlbum", "deck.slide.saveBackground", "deck.slide.backgroundImage", "deck.insert.image", "deck.image.save",
        "deck.image.externalEdit", "deck.object.openPackaged", "deck.slide.insertFromFile",
        "folio.style.load", "folio.style.export", "folio.insert.document", "folio.insert.subdocument", "folio.changes.compare",
        "folio.changes.merge", "folio.insert.image", "folio.image.save",
        "ledger.edit.compare", "ledger.edit.merge", "ledger.image.svg", "ledger.image.raster", "ledger.image.save",
        "ledger.image.externalEdit", "ledger.insert.objectFile", "ledger.object.openPackaged", "ledger.data.refresh",
        "ledger.data.provider", "ledger.data.providerRefresh", "ledger.data.xmlSource", "ledger.sheet.fromFile",
    ];

    [Fact]
    public Task Every_registered_command_that_reaches_files_is_refused_to_macros() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var policy = provider.GetRequiredService<IScriptableCommandPolicy>();

        var allowed = ReachingOutside.Where(id => registry.Find(new CommandId(id)) is not { } command || policy.Allows(command)).ToList();

        Assert.Empty(allowed);
    }, CancellationToken.None);

    private sealed class NoDialogs : IDialogService
    {
        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) => Task.FromResult<TResult?>(default);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }
    }

    [Fact]
    public Task A_refused_command_is_explained_in_the_interface_language_without_a_parameter_suffix() => headless.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Sheets, "Book", new Panel(), new UndoStack()));
        var registry = new CommandRegistry(texts);
        var commands = new ScriptCommands(registry, () => throw new InvalidOperationException(), workspace, new ScriptableCommandPolicy(), new NoDialogs(), new MacroEditorSessions(), new PulseOffice.UI.Controls.Services.AutomationStartedCommands(), texts);

        var unknown = Assert.Throws<InvalidOperationException>(() => commands.Run(ModuleKind.Sheets, "nope.x"));

        Assert.Equal(texts.Format("macro.command.unknown", "nope.x"), unknown.Message);
        Assert.DoesNotContain("Parameter", unknown.Message, StringComparison.Ordinal);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class NoOutput : IScriptOutput
    {
        public void Write(string line)
        {
        }

        public IDisposable Capture(Action<string> sink) => new MemoryStream();
    }

    private sealed class NoDocumentation : IScriptDocumentation
    {
        public IReadOnlyList<DocumentationTopic> Topics(ModuleKind module) => [];

        public IReadOnlyList<DocumentationTopic> Search(ModuleKind module, string query) => [];
    }

    private static Dictionary<string, string> Labels() => new[]
    {
        "default", "run", "stop", "check", "guide", "close", "name", "save", "output", "search", "macros", "newMacro", "duplicate", "delete",
        "empty", "runtime", "runtimeUnsandboxed", "noTopic", "unnamed", "saved", "deleted", "deleteConfirm", "deleteQuestion", "untitled",
        "guide.title", "guide.editor", "guide.docs", "guide.language", "guide.lists", "example", "parameters", "diagnostic", "diagnostic.note",
    }.ToDictionary(key => key, key => key);

    [Fact]
    public Task The_output_pane_wraps_long_lines() => headless.Session.Dispatch(() =>
    {
        var view = new MacroEditorView([new JavaScriptEngine()], (_, _) => throw new NotSupportedException(), new ScriptApiCatalog(),
            new NoDocumentation(), new NoOutput(), Labels(), new MacroLibrary());
        var window = new Window { Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var output = view.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsReadOnly && box.AcceptsReturn);
        Assert.Equal(Avalonia.Media.TextWrapping.Wrap, output.TextWrapping);
        window.Close();
    }, CancellationToken.None);
}
