using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Formats;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioExportChooserTitleTests
{
    [Fact]
    public Task The_xhtml_export_chooser_is_titled_for_xhtml() => FolioScene.RunAsync(async () =>
    {
        var scene = new FolioScene();
        var services = scene.Services;
        var files = new TitleRecorder();
        var commands = new FolioExportCommands(services.GetRequiredService<IActiveFolioContext>(), new XhtmlOnly(), files, null!,
            services.GetRequiredService<IStatusBarService>(), services.GetRequiredService<ITextCatalog>(), null!, null!, null!, null!, services.GetRequiredService<PulseOffice.Shell.IDocumentWorkspace>(), NullLogger<FolioExportCommands>.Instance);

        await commands.GetCommands().Single(command => command.Id.Value == "folio.file.exportXhtml")
            .Execute(new CommandContext(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen), CancellationToken.None);

        Assert.Equal(services.GetRequiredService<ITextCatalog>()["dialog.exportXhtml.title"], files.Title);
    });

    private sealed class TitleRecorder : IFileDialogService
    {
        public string? Title { get; private set; }

        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) => Task.FromResult<ChosenFile?>(null);

        public Task<ChosenFile?> OpenFileInAsync(string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) => Task.FromResult<ChosenFile?>(null);

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
        {
            Title = title;
            return Task.FromResult<ChosenFile?>(null);
        }
    }

    private sealed class XhtmlOnly : ITextDocumentFormatRegistry, ITextDocumentWriter
    {
        public TextDocumentFormat Format { get; } = new() { Id = "xhtml", DisplayName = "XHTML", Extensions = [".xhtml"], MimeType = "application/xhtml+xml", ExportOnly = true };

        public IReadOnlyList<TextDocumentFormat> ReadableFormats => [];

        public IReadOnlyList<TextDocumentFormat> WritableFormats => [];

        public IReadOnlyList<TextDocumentFormat> ExportFormats => [Format];

        public TextDocumentFormat Native => Format;

        public ITextDocumentReader? ReaderFor(string path) => null;

        public ITextDocumentWriter? WriterFor(string path) => this;

        public ITextDocumentReader? ReaderForContent(Stream stream) => null;

        public OperationResult<TextDocument> Read(string path, Stream stream) => throw new NotSupportedException();

        public FidelityReport CheckFidelity(TextDocument document) => throw new NotSupportedException();

        public OperationResult<bool> Write(TextDocument document, Stream stream) => throw new NotSupportedException();
    }
}
