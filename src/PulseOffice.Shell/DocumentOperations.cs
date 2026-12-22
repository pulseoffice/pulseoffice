using PulseOffice.Foundation.Modules;
using PulseOffice.Printing;

namespace PulseOffice.Shell;

public interface IDocumentOperations
{
    ModuleKind Module { get; }

    string SuggestedName(OpenDocument document);

    IPrintableDocument? BuildPrintable(OpenDocument document);

    IPrintableDocument? BuildPrintable(OpenDocument document, bool comments) => BuildPrintable(document);

    PrintProfile Print(OpenDocument document) => new(string.Empty, []);

    IPrintableDocument? BuildPrintable(OpenDocument document, PrintContent content) => BuildPrintable(document, content.Comments);

    IPrintableDocument? BuildExportable(OpenDocument document, bool comments) => BuildPrintable(document, comments);

    IPrintableDocument? PreviewFile(string path) => null;

    IPrintableDocument? BuildPages(OpenDocument document) => BuildPrintable(document);

    IPrintableDocument? BuildRange(OpenDocument document, string reference) => null;

    PdfExportProfile PdfExport(OpenDocument document) => new(HasHeadings: true, LayoutLabel: string.Empty, Layouts: []);

    bool SupportsPrintComments(OpenDocument document) => false;

    bool PrintCommentsByDefault => false;

    bool SupportsPrintMarkup(OpenDocument document) => false;

    bool PrintMarkupByDefault(OpenDocument document) => false;

    PulseOffice.Document.Metadata.DocumentProperties? Properties(OpenDocument document);

    IReadOnlyList<DocumentStatistic> Statistics(OpenDocument document) => [];

    bool InsertImage(OpenDocument document, byte[] data, string name) => false;

    PulseOffice.Security.IMacroSignatureHolder? MacroSigning(OpenDocument document) =>
        document.Model as PulseOffice.Security.IMacroSignatureHolder;

    string NativeExtension { get; }

    string OfficeExtension { get; }

    bool WriteTo(OpenDocument document, string path);

    bool WriteTo(OpenDocument document, string path, Stream destination);

    IReadOnlyList<string> WritableExtensions => [NativeExtension, OfficeExtension];

    PulseOffice.Formats.FidelityReport CheckFidelity(OpenDocument document, string path) => PulseOffice.Formats.FidelityReport.Perfect;

    string? RenderHtml(OpenDocument document);

    PulseOffice.Document.Versions.DocumentVersionCollection? Versions(OpenDocument document);

    PulseOffice.Document.Versions.VersionComparison? CompareVersion(OpenDocument document, string path) => null;

    string TemplateExtension { get; }

    string? OfficeTemplateExtension { get; }

}

public sealed record DocumentStatistic(string LabelKey, long Value);

public sealed record PdfExportLayout(string Label, Func<bool, IPrintableDocument> Build);

public sealed record PdfExportProfile(bool HasHeadings, string LayoutLabel, IReadOnlyList<PdfExportLayout> Layouts)
{
    public string? IncludeHiddenLabel { get; init; }
}

public interface IDocumentOperationsCatalog
{
    IReadOnlyList<IDocumentOperations> All { get; }

    IDocumentOperations? For(OpenDocument? document);
}

public sealed class DocumentOperationsCatalog(IEnumerable<IDocumentOperations> operations) : IDocumentOperationsCatalog
{
    private readonly IReadOnlyList<IDocumentOperations> _operations = [.. operations];

    public IReadOnlyList<IDocumentOperations> All => _operations;

    public IDocumentOperations? For(OpenDocument? document) =>
        document is null ? null : _operations.FirstOrDefault(candidate => candidate.Module == document.Module);
}
