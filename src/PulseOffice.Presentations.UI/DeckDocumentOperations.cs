using PulseOffice.Foundation.Modules;
using PulseOffice.Printing;
using PulseOffice.Shell;

namespace PulseOffice.Presentations.UI;

public sealed class DeckDocumentOperations(
    IDeckPublisher publisher,
    PulseOffice.Formats.IPresentationFormatRegistry formats,
    IActiveDeckContext context,
    PulseOffice.Platform.IAtomicFileWriter atomic,
    PulseOffice.Localization.ITextCatalog texts,
    PulseOffice.Document.Versions.IVersionSequenceComparer comparer) : IDocumentOperations
{
    public PulseOffice.Document.Versions.VersionComparison? CompareVersion(OpenDocument document, string path)
    {
        if (document?.Model is not Presentation current) return null;
        using var stream = File.OpenRead(path);
        if (formats.Read(path, stream).Value is not { } saved) return null;
        return comparer.Compare(Items(saved), Items(current));
    }

    private IReadOnlyList<PulseOffice.Document.Versions.VersionItem> Items(Presentation deck) =>
        [.. deck.Slides.Select((slide, index) => new PulseOffice.Document.Versions.VersionItem(
            texts.Format("versions.compare.slide", index + 1),
            string.Join("\n", slide.Elements.OfType<TextElement>().OrderBy(element => element.ZOrder)
                .SelectMany(element => element.Text.Paragraphs)
                .Select(paragraph => paragraph.Runs.Count > 0 ? string.Concat(paragraph.Runs.Select(run => run.Text)) : paragraph.Text)
                .Where(line => line.Length > 0))))];

    private IReadOnlyList<(string Label, DeckExportLayout Layout)> Layouts(Presentation deck) =>
    [
        (texts["deck.export.layout.slides"], DeckExportLayout.Slides),
        (texts["deck.export.layout.notes"], DeckExportLayout.Notes),
        (texts.Format("deck.export.layout.handoutMaster", deck.Handout.SlidesPerPage), DeckExportLayout.Handout),
        (texts["deck.export.layout.handout2"], DeckExportLayout.Handout2),
        (texts["deck.export.layout.handout3"], DeckExportLayout.Handout3),
        (texts["deck.export.layout.handout4"], DeckExportLayout.Handout4),
        (texts["deck.export.layout.handout6"], DeckExportLayout.Handout6),
        (texts["deck.export.layout.handout9"], DeckExportLayout.Handout9),
        (texts["deck.export.layout.outline"], DeckExportLayout.Outline),
    ];

    private string? IncludeHiddenLabel(Presentation deck) =>
        deck.Slides.Any(slide => slide.Hidden) ? texts["deck.export.includeHidden"] : null;

    public PdfExportProfile PdfExport(OpenDocument document)
    {
        if (document.Model is not Presentation { Slides.Count: > 0 } deck)
            return new(HasHeadings: true, LayoutLabel: string.Empty, Layouts: []);

        return new(HasHeadings: true, LayoutLabel: texts["deck.export.layout"], Layouts:
            [.. Layouts(deck).Select(entry => new PdfExportLayout(entry.Label, includeHidden => publisher.BuildExportable(deck, entry.Layout, includeHidden)))])
        {
            IncludeHiddenLabel = IncludeHiddenLabel(deck),
        };
    }

    public PrintProfile Print(OpenDocument document) =>
        document.Model is Presentation { Slides.Count: > 0 } deck
            ? new(texts["deck.export.layout"], [.. Layouts(deck).Select(entry => entry.Label)]) { IncludeHiddenLabel = IncludeHiddenLabel(deck) }
            : new(string.Empty, []);

    public IPrintableDocument? BuildPrintable(OpenDocument document, PrintContent content)
    {
        if (document.Model is not Presentation { Slides.Count: > 0 } deck) return null;
        var layouts = Layouts(deck);
        return publisher.BuildPrintable(deck, layouts[Math.Clamp(content.Layout, 0, layouts.Count - 1)].Layout, content.IncludeHidden);
    }

    public bool InsertImage(OpenDocument document, byte[] data, string name) =>
        context.Target is { } target && ReferenceEquals(target.Deck, document.Model) && target.InsertImageBytes(data, name);

    public ModuleKind Module => ModuleKind.Presentations;

    public string SuggestedName(OpenDocument document) => System.IO.Path.GetFileNameWithoutExtension(document.Title);

    public IPrintableDocument? PreviewFile(string path)
    {
        using var stream = File.OpenRead(path);
        return formats.Read(path, stream).Value is { Slides.Count: > 0 } deck ? publisher.BuildPrintable(deck, DeckExportLayout.Slides) : null;
    }

    public IPrintableDocument? BuildPrintable(OpenDocument document) =>
        document.Model is Presentation { Slides.Count: > 0 } deck
            ? publisher.BuildPrintable(deck, DeckExportLayout.Slides)
            : null;

    public IPrintableDocument? BuildPages(OpenDocument document) =>
        document.Model is Presentation { Slides.Count: > 0 } deck ? publisher.BuildEverySlide(deck) : null;

    public IPrintableDocument? BuildExportable(OpenDocument document, bool comments) =>
        document.Model is Presentation { Slides.Count: > 0 } deck
            ? publisher.BuildExportable(deck, DeckExportLayout.Slides)
            : null;

    public PulseOffice.Document.Metadata.DocumentProperties? Properties(OpenDocument document) =>
        (document.Model as Presentation)?.Properties;

    public IReadOnlyList<DocumentStatistic> Statistics(OpenDocument document) =>
        document.Model is Presentation deck
            ?
            [
                new("properties.stat.slides", deck.Slides.Count),
                new("properties.stat.objects", deck.Slides.Sum(slide => (long)slide.Elements.Count)),
            ]
            : [];

    public string NativeExtension => "odp";

    public string OfficeExtension => "pptx";

    public bool WriteTo(OpenDocument document, string path) =>
        atomic.Replace(path, stream => WriteTo(document, path, stream), written => written);

    public bool WriteTo(OpenDocument document, string path, Stream destination)
    {
        if (document.Model is not Presentation deck || formats.WriterFor(path) is not { } writer) return false;
        return writer.Write(deck, destination).Succeeded;
    }

    public IReadOnlyList<string> WritableExtensions =>
        [.. formats.WritableFormats.SelectMany(format => format.Extensions).Select(extension => extension.TrimStart('*', '.').ToLowerInvariant()).Distinct(StringComparer.Ordinal)];

    public PulseOffice.Formats.FidelityReport CheckFidelity(OpenDocument document, string path) =>
        document.Model is not Presentation deck || formats.WriterFor(path) is not { } writer ? PulseOffice.Formats.FidelityReport.Perfect : writer.CheckFidelity(deck);

    public string? RenderHtml(OpenDocument document) =>
        document.Model is Presentation deck ? publisher.BuildHtml(deck) : null;

    public PulseOffice.Document.Versions.DocumentVersionCollection? Versions(OpenDocument document) =>
        (document.Model as Presentation)?.Versions;

    public string TemplateExtension => "otp";

    public string? OfficeTemplateExtension => "potx";

}
