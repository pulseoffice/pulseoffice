using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round176OpenThroughLinkTests : IDisposable
{
    private readonly string _folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-r176-" + Guid.NewGuid().ToString("N"));

    public Round176OpenThroughLinkTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_file_open_through_its_target_is_found_through_a_symbolic_link()
    {
        var target = Path.Combine(_folder, "letter.odt");
        File.WriteAllBytes(target, [1]);
        var link = Path.Combine(_folder, "link.odt");
        try { File.CreateSymbolicLink(link, target); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { Assert.Skip("Symbolic links are not available here."); }
        var workspace = new DocumentWorkspace();
        var open = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "letter", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        open.RestoreLocation(target);
        workspace.Open(open);
        var router = new DocumentOpenRouter([], null!, new FakeTextCatalog(), workspace, null!, new PulseOffice.Platform.RuntimeHostSystem());

        Assert.Same(open, router.FindOpen(link));
    }

    private sealed class SlowOpener(IDocumentWorkspace workspace) : IWorkspaceOpener
    {
        public TaskCompletionSource Finished { get; } = new();

        public PulseOffice.Foundation.Modules.ModuleKind Module => PulseOffice.Foundation.Modules.ModuleKind.Documents;

        public IReadOnlyList<PulseOffice.Platform.FileFilter> ReadableFilters => [];

        public bool Handles(string path) => true;

        public async Task OpenAsync(string path, CancellationToken ct = default)
        {
            workspace.Open(new OpenDocument(Module, "letter", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { IsLoading = true, LoadingPath = path });
            await Finished.Task;
        }

        public Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default) => Task.FromResult(false);
    }

    [Fact]
    public async Task Opening_a_file_that_is_still_loading_shows_its_loading_tab()
    {
        var workspace = new DocumentWorkspace();
        var opener = new SlowOpener(workspace);
        var router = new DocumentOpenRouter([opener], null!, new FakeTextCatalog(), workspace, null!, new PulseOffice.Platform.RuntimeHostSystem());
        var path = Path.Combine(_folder, "letter.odt");

        var first = router.EditAsync(path, TestContext.Current.CancellationToken);
        var loading = workspace.Active;
        var other = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "other", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        workspace.Open(other);
        await router.EditAsync(path, TestContext.Current.CancellationToken);

        Assert.Same(loading, workspace.Active);
        opener.Finished.SetResult();
        await first;
    }
}
