using PulseOffice.Formats;
using PulseOffice.Foundation.Modules;
using PulseOffice.Printing;
using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Shell;

public sealed class FolioDocumentOperations(
    PulseOffice.Documents.UI.Rendering.IFolioPrintables printables,
    PulseOffice.Documents.UI.Rendering.IFolioViewMarks marks,
    ITextDocumentFormatRegistry formats,
    PulseOffice.Documents.UI.Editing.IFolioImages images,
    PulseOffice.Documents.Layout.Flow.IPrintLayouts paginated,
    PulseOffice.Platform.IAtomicFileWriter atomic,
    PulseOffice.Documents.Blocks.IBlockTree tree,
    PulseOffice.Document.Versions.IVersionSequenceComparer comparer,
    PulseOffice.Localization.ITextCatalog texts,
    PulseOffice.Documents.Editing.IDocumentStatisticsCounter counter) : IDocumentOperations
{
    public IReadOnlyList<DocumentStatistic> Statistics(OpenDocument document)
    {
        if (document?.Model is not TextDocument text) return [];
        var counted = counter.Count(tree.Paragraphs(text.Body).Select(paragraph => paragraph.Text));
        List<DocumentStatistic> rows =
        [
            new("properties.stat.words", counted.Words),
            new("properties.stat.characters", counted.Characters),
            new("properties.stat.charactersNoSpaces", counted.CharactersWithoutSpaces),
            new("properties.stat.paragraphs", counted.Paragraphs),
        ];
        if (document.View is FolioView view) rows.Add(new("properties.stat.pages", Whole(view.Editor).Pages.Count));
        return rows;
    }

    public PulseOffice.Document.Versions.VersionComparison? CompareVersion(OpenDocument document, string path)
    {
        if (document?.Model is not TextDocument current) return null;
        using var stream = File.OpenRead(path);
        if (formats.Read(path, stream).Value is not { } saved) return null;
        return comparer.Compare(Items(saved), Items(current));
    }

    private IReadOnlyList<PulseOffice.Document.Versions.VersionItem> Items(TextDocument text) =>
        [.. tree.Paragraphs(text.Body).Select((paragraph, index) =>
            new PulseOffice.Document.Versions.VersionItem(texts.Format("versions.compare.paragraph", index + 1), paragraph.Text))];

    public bool InsertImage(OpenDocument document, byte[] data, string name) =>
        document?.View is FolioView view && images.Insert(view.Editor, data, name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ? "image/jpeg" : "image/png", name);

    public ModuleKind Module => ModuleKind.Documents;

    public string SuggestedName(OpenDocument document) => Path.GetFileNameWithoutExtension(document.Title);

    public IPrintableDocument? BuildPrintable(OpenDocument document) => BuildPrintable(document, marks.PrintComments);

    public IPrintableDocument? BuildPrintable(OpenDocument document, bool comments) =>
        document?.View is FolioView view ? printables.From(paginated.Of(view.Editor.Document, Whole(view.Editor)), view.Editor.Document, comments) : null;

    private static PulseOffice.Documents.Layout.Tree.DocumentLayout Whole(PulseOffice.Documents.UI.Editing.FolioEditor editor) =>
        editor.Progressive is { IsPending: true } pending ? pending.Completed.GetAwaiter().GetResult() : editor.Layout;

    public IPrintableDocument? BuildPrintable(OpenDocument document, PrintContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (document?.View is not FolioView view) return null;
        var text = view.Editor.Document;
        var markupChanges = content.Markup is { } markup && markup != text.Changes.ShowChanges;
        var revealsHidden = content.IncludeHidden && HasHiddenText(text);
        if (!markupChanges && !revealsHidden) return BuildPrintable(document, content.Comments);
        var copy = text.Clone();
        if (content.Markup is { } shown) copy.Changes.ShowChanges = shown;
        if (revealsHidden)
            foreach (var paragraph in tree.Paragraphs(copy.Body).Where(paragraph => paragraph.Content.Runs.Any(run => run.Hidden == true)))
                paragraph.Content = paragraph.Content.WithRuns([.. paragraph.Content.Runs.Select(run => run.Hidden == true ? run with { Hidden = null } : run)]);
        return printables.From(paginated.Layout(copy), copy, content.Comments);
    }

    private bool HasHiddenText(TextDocument text) =>
        tree.Paragraphs(text.Body).Any(paragraph => paragraph.Content.Runs.Any(run => run.Hidden == true));

    public PrintProfile Print(OpenDocument document) =>
        new(string.Empty, []) { IncludeHiddenLabel = document.Model is TextDocument text && HasHiddenText(text) ? texts["folio.print.hiddenText"] : null };

    public bool SupportsPrintMarkup(OpenDocument document) => document.Model is TextDocument { Changes.All.Count: > 0 };

    public bool PrintMarkupByDefault(OpenDocument document) => document.Model is TextDocument text && text.Changes.ShowChanges;

    public IPrintableDocument? PreviewFile(string path)
    {
        using var stream = File.OpenRead(path);
        return formats.Read(path, stream).Value is { } text ? printables.From(paginated.Layout(text), text, printComments: false) : null;
    }

    public bool SupportsPrintComments(OpenDocument document) => document.Model is TextDocument { Comments.All.Count: > 0 };

    public bool PrintCommentsByDefault => marks.PrintComments;

    public PulseOffice.Document.Metadata.DocumentProperties? Properties(OpenDocument document) => (document.Model as TextDocument)?.Properties;

    public string NativeExtension => "odt";

    public string OfficeExtension => "docx";

    public bool WriteTo(OpenDocument document, string path) =>
        atomic.Replace(path, stream => WriteTo(document, path, stream), written => written);

    public bool WriteTo(OpenDocument document, string path, Stream destination)
    {
        if (document.Model is not TextDocument text || formats.WriterFor(path) is not { } writer) return false;
        return writer.Write(text, destination).Succeeded;
    }

    public IReadOnlyList<string> WritableExtensions =>
        [.. formats.WritableFormats.Concat(formats.ExportFormats).SelectMany(format => format.Extensions).Select(extension => extension.TrimStart('*', '.').ToLowerInvariant()).Distinct(StringComparer.Ordinal)];

    public PulseOffice.Formats.FidelityReport CheckFidelity(OpenDocument document, string path) =>
        document.Model is not TextDocument text || formats.WriterFor(path) is not { } writer ? PulseOffice.Formats.FidelityReport.Perfect : writer.CheckFidelity(text);

    public string? RenderHtml(OpenDocument document)
    {
        if (document?.Model is not TextDocument text || formats.WriterFor("page.html") is not { } writer) return null;
        using var buffer = new MemoryStream();
        return writer.Write(text, buffer).Succeeded ? System.Text.Encoding.UTF8.GetString(buffer.ToArray()) : null;
    }

    public PulseOffice.Document.Versions.DocumentVersionCollection? Versions(OpenDocument document) => (document.Model as TextDocument)?.Versions;

    public string TemplateExtension => "ott";

    public string? OfficeTemplateExtension => "dotx";

}
