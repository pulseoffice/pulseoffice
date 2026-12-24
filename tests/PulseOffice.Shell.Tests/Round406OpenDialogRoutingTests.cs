using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round406OpenDialogRoutingTests
{
    private sealed class Opener(ModuleKind module, FileFilter filter) : IWorkspaceOpener
    {
        public List<string> Opened { get; } = [];

        public ModuleKind Module => module;

        public IReadOnlyList<FileFilter> ReadableFilters { get; } = [filter];

        public bool Handles(string path) => path.EndsWith(".txt", StringComparison.Ordinal);

        public Task OpenAsync(string path, CancellationToken ct = default)
        {
            Opened.Add(path);
            return Task.CompletedTask;
        }

        public Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default) => Task.FromResult(false);
    }

    private sealed class Chooser(Func<IReadOnlyList<FileFilter>, ChosenFile> choose) : IFileDialogService
    {
        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
            Task.FromResult<ChosenFile?>(choose(filters));

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
            Task.FromResult<ChosenFile?>(null);
    }

    private sealed class Templates : ITemplateLibrary
    {
        public string Folder => string.Empty;

        public IReadOnlyList<string> Extensions => [];

        public IReadOnlyList<TemplateEntry> Entries() => [];

        public IDocumentOperations? ModuleFor(string path) => null;

        public bool IsTemplate(string path) => false;

        public PulseOffice.Printing.IPrintableDocument? FirstPages(TemplateEntry entry) => null;
    }

    private static ChosenFile File(string path, FileFilter? filter, bool readOnly = false) => new(path, Path.GetFileName(path))
    {
        OpenRead = _ => Task.FromResult<Stream>(new MemoryStream()),
        OpenWrite = _ => Task.FromResult<Stream>(new MemoryStream()),
        Filter = filter,
        ReadOnlyRequested = readOnly,
    };

    [Fact]
    public async Task The_chosen_filter_decides_the_module_for_an_extension_two_modules_read()
    {
        var folio = new Opener(ModuleKind.Documents, new FileFilter("Text", [".txt"]));
        var ledger = new Opener(ModuleKind.Sheets, new FileFilter("Text", [".tsv", ".txt"]));
        var router = new DocumentOpenRouter([folio, ledger], new Chooser(filters => File("/data/rows.txt", filters.Single(filter => ReferenceEquals(filter, ledger.ReadableFilters[0])))),
            new FakeTextCatalog(), new DocumentWorkspace(), new Templates(), new RuntimeHostSystem());

        await router.OpenDialogAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["/data/rows.txt"], ledger.Opened);
        Assert.Empty(folio.Opened);
    }

    [Fact]
    public async Task A_read_only_request_never_turns_an_already_open_modified_tab_read_only()
    {
        var workspace = new DocumentWorkspace();
        var open = new OpenDocument(ModuleKind.Documents, "notes", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        open.RestoreLocation("/data/notes.txt");
        open.MarkModified();
        workspace.Open(open);
        var folio = new Opener(ModuleKind.Documents, new FileFilter("Text", [".txt"]));
        var router = new DocumentOpenRouter([folio], new Chooser(_ => File("/data/notes.txt", null, readOnly: true)),
            new FakeTextCatalog(), workspace, new Templates(), new RuntimeHostSystem());

        await router.OpenDialogAsync(TestContext.Current.CancellationToken);

        Assert.False(open.IsReadOnly);
        Assert.True(open.IsModified);
    }
}
