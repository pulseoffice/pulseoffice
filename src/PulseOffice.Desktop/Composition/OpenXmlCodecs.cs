using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Formats;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Formats.OpenXml.Wordprocessing;

namespace PulseOffice.Desktop.Composition;

public sealed class OpenXmlCodecs(IServiceProvider services)
{
    private readonly Lazy<DocxComposer> _docx = new(() => new DocxComposer(
        new PulseOffice.Documents.Styles.DirectFormatting(),
        services.GetRequiredService<PulseOffice.Documents.Styles.IDefaultStyleSheetFactory>(),
        services.GetRequiredService<SignatureLineImage>(),
        services.GetRequiredService<VectorFallback>(),
        services.GetRequiredService<IOpenXmlCharacterGuard>()));

    public ISpreadsheetReader WorkbookReader(bool template) =>
        new DeferredSpreadsheetReader(template ? XlsxFormat.Template : XlsxFormat.Descriptor,
            () => template ? new XlsxSpreadsheetReader(XlsxFormat.Template) : new XlsxSpreadsheetReader());

    public ISpreadsheetWriter WorkbookWriter(bool template) =>
        new DeferredSpreadsheetWriter(template ? XlsxFormat.Template : XlsxFormat.Descriptor,
            () => new XlsxSpreadsheetWriter(services.GetRequiredService<SignatureLineImage>(), services.GetRequiredService<VectorFallback>(), template,
                services.GetRequiredService<IOpenXmlCharacterGuard>()));

    public IPresentationReader PresentationReader(bool template) =>
        new DeferredPresentationReader(template ? OoxmlFormats.PresentationTemplate : OoxmlFormats.Presentation, () => template
            ? new PptxReader(services.GetRequiredService<PulseOffice.Presentations.IThemeCatalog>(), services.GetRequiredService<PulseOffice.Presentations.IMasterFactory>(), PptxFlavour.Template)
            : ActivatorUtilities.CreateInstance<PptxReader>(services));

    public IPresentationWriter PresentationWriter(bool template) =>
        new DeferredPresentationWriter(template ? OoxmlFormats.PresentationTemplate : OoxmlFormats.Presentation, () => new PptxWriter(Presentation(template),
            services.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>(), services.GetRequiredService<IOpenXmlCharacterGuard>()));

    public ITextDocumentReader TextReader(DocxFlavourKind kind) =>
        new DeferredTextDocumentReader(TextFormat(kind), () => _docx.Value.Reader(Text(kind)));

    public ITextDocumentWriter TextWriter(DocxFlavourKind kind) =>
        new DeferredTextDocumentWriter(TextFormat(kind), () => _docx.Value.Writer(Text(kind)));

    private static PptxFlavour Presentation(bool template) => template ? PptxFlavour.Template : PptxFlavour.Presentation;

    private static TextDocumentFormat TextFormat(DocxFlavourKind kind) => kind switch
    {
        DocxFlavourKind.Template => OoxmlFormats.DocumentTemplate,
        DocxFlavourKind.MacroEnabled => OoxmlFormats.MacroEnabledDocument,
        _ => OoxmlFormats.Document,
    };

    private static DocxFlavour Text(DocxFlavourKind kind) => kind switch
    {
        DocxFlavourKind.Template => DocxFlavour.Template,
        DocxFlavourKind.MacroEnabled => DocxFlavour.MacroEnabled,
        _ => DocxFlavour.Document,
    };
}

public enum DocxFlavourKind { Document, Template, MacroEnabled }
