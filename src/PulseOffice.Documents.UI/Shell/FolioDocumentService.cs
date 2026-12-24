using PulseOffice.Formats;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.Documents.UI.Shell;

public interface IFolioDocumentService : IWorkspaceOpener, IDocumentFileService
{
    Task<TextDocument?> ReadAsync(string path, CancellationToken ct = default);
}

public sealed class FolioModuleFormats(ITextDocumentFormatRegistry formats) : IModuleFormats<TextDocument>
{
    public IReadOnlyList<FileFilter> ReadableFilters => Filters(formats.ReadableFormats);

    public IReadOnlyList<FileFilter> WritableFilters => Filters(formats.WritableFormats);

    public string NativeExtension => formats.Native.Extensions[0];

    public string InterchangeExtension => ".docx";

    public bool CanRead(string path) => formats.ReaderFor(path) is not null;

    public IModuleWriter<TextDocument>? WriterFor(string path) => Adapt(formats.WriterFor(path));

    public IModuleWriter<TextDocument>? NativeWriter => Adapt(formats.WriterFor(NativeExtension));

    public OperationResult<TextDocument> Read(string path, Stream stream) => formats.Read(path, stream);

    private static DelegatingModuleWriter<TextDocument>? Adapt(ITextDocumentWriter? writer) =>
        writer is null ? null : new(writer.CheckFidelity, writer.Write);

    private static IReadOnlyList<FileFilter> Filters(IReadOnlyList<TextDocumentFormat> list) =>
        [.. list.OrderByDescending(format => format.IsNative).Select(format => new FileFilter(format.DisplayName, format.Extensions))];
}

public sealed class FolioDocumentService(
    FolioModuleFormats formats,
    DocumentServiceContext context,
    IFolioDocumentFactory documents,
    PulseOffice.Documents.Fields.IFileNameFields fileNames) : ModuleDocumentService<TextDocument>(formats, context), IFolioDocumentService
{
    public override ModuleKind Module => ModuleKind.Documents;

    protected override string? LanguageOf(TextDocument model) => model.Language ?? model.Styles.DefaultCharacter.Language;

    protected override OpenDocument CreateDocument(TextDocument model, string name)
    {
        fileNames.Name(model, name);
        return documents.CreateFrom(model, name);
    }

    protected override Func<string, OpenDocument> Prepare(TextDocument model, string name, IProgress<double> progress, CancellationToken ct)
    {
        fileNames.Name(model, name);
        var prepared = documents.Prepare(model, progress, ct);
        return title => documents.CreateFrom(prepared, title);
    }

    protected override void Loaded(TextDocument model)
    {
        if (model.Objects.All.Any(item => item.Content is PulseOffice.Documents.Objects.EmbeddedContent { Value: PulseOffice.Drawing.Assets.RasterImageObject { Data.IsEmpty: true, LinkPath.Length: > 0 } }))
            Status.Report(Texts["links.notLoaded"], NotificationSeverity.Info);
    }

    protected override Action Stamp(TextDocument model, string fileName)
    {
        var previousName = model.FileName;
        var previousProperties = new PulseOffice.Document.Metadata.DocumentProperties();
        previousProperties.CopyFrom(model.Properties);
        fileNames.Name(model, fileName);
        model.Properties.MarkSaved("PulseOffice", Identity.Name);
        return () =>
        {
            model.Properties.CopyFrom(previousProperties);
            if (!string.Equals(model.FileName, previousName, StringComparison.Ordinal)) fileNames.Name(model, previousName);
        };
    }
}
