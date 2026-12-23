using Avalonia.Controls;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Remote;
using PulseOffice.Remote.UI;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ShellRemoteCommandsTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-remote-").FullName;

    private sealed class Connections : IRemoteConnectionDirectory
    {
        public IReadOnlyList<RemoteConnection> All => [];

        public RemoteConnection? Find(string name) => null;

        public void Save(RemoteConnection connection) { }

        public bool Remove(string name) => false;
    }

    private sealed class Choosing(RemoteChoice choice) : IDialogService
    {
        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult((TResult?)(object)choice);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }
    }

    private sealed class Uploads : IRemoteUploads
    {
        public int Count { get; private set; }

        public Task<RemoteUploadResult> UploadAsync(RemoteUploadRequest request, IRemoteCopyTarget copies, CancellationToken ct = default)
        {
            Count++;
            return Task.FromResult(new RemoteUploadResult(RemoteUploadStatus.Cancelled, null, null));
        }
    }

    private sealed class CountingSaver : IDocumentSaver
    {
        public int Saves { get; private set; }

        public bool CanSave(OpenDocument document) => true;

        public Task<bool> SaveAsync(OpenDocument document, CancellationToken ct = default)
        {
            Saves++;
            document.MarkSaved(document.Path!, Path.GetFileName(document.Path!));
            return Task.FromResult(true);
        }
    }

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, AgentDocumentHoldTests.Inert>();

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task The_local_file_is_written_before_the_upload_only_when_modified(bool modified, int saves)
    {
        var path = Path.Combine(_folder, "lettera.odt");
        await File.WriteAllTextAsync(path, "x", TestContext.Current.CancellationToken);
        var workspace = new DocumentWorkspace();
        var document = new OpenDocument(ModuleKind.Documents, "lettera", new Panel(), new UndoStack());
        document.MarkSaved(path, "lettera.odt");
        if (modified) document.MarkModified();
        workspace.Open(document);
        var saver = new CountingSaver();
        var uploads = new Uploads();
        var texts = new TextCatalog(UiLanguage.English);
        var choice = new RemoteChoice(new RemoteConnection { Name = "Server", Protocol = RemoteProtocol.WebDav }, "/lettera.odt");
        var commands = new ShellRemoteCommands(workspace, Fake<IDocumentOpenRouter>(), [saver], new DocumentOperationsCatalog([]), new Connections(),
            Fake<IRemoteStorageProvider>(), Fake<IRemoteDocuments>(), Fake<IRemoteSignIn>(), new PulseOffice.UI.Icons.IconCatalog(), Fake<IRemoteCredentials>(),
            new RemoteFileNames(), uploads, new Choosing(choice), Fake<IStatusBarService>(), texts, new DiagnosticTexts(texts), Fake<PulseOffice.Platform.ITemporaryFiles>());

        await commands.GetCommands().Single(command => command.Id.Value == "shell.file.saveAsRemote").Execute(CommandContext.Empty, TestContext.Current.CancellationToken);

        Assert.Equal(saves, saver.Saves);
        Assert.Equal(1, uploads.Count);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
