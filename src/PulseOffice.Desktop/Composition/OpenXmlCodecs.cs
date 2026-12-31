using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Formats;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Formats.OpenXml.Wordprocessing;

namespace PulseOffice.Desktop.Composition;

public sealed class OpenXmlCodecs(IServiceProvider services)
{
    private OpenXmlCodecFactory? _factory;

    private OpenXmlCodecFactory Factory => _factory ?? Interlocked.CompareExchange(ref _factory, new OpenXmlCodecFactory(services), null) ?? _factory;

    public ISpreadsheetReader WorkbookReader(bool template) =>
        new DeferredSpreadsheetReader(Workbook(template), () => Factory.WorkbookReader(template));

    public ISpreadsheetWriter WorkbookWriter(bool template) =>
        new DeferredSpreadsheetWriter(Workbook(template), () => Factory.WorkbookWriter(template));

    public IPresentationReader PresentationReader(bool template) =>
        new DeferredPresentationReader(Presentation(template), () => Factory.PresentationReader(template));

    public IPresentationWriter PresentationWriter(bool template) =>
        new DeferredPresentationWriter(Presentation(template), () => Factory.PresentationWriter(template));

    public ITextDocumentReader TextReader(DocxFlavourKind kind) =>
        new DeferredTextDocumentReader(TextFormat(kind), () => Factory.TextReader(kind));

    public ITextDocumentWriter TextWriter(DocxFlavourKind kind) =>
        new DeferredTextDocumentWriter(TextFormat(kind), () => Factory.TextWriter(kind));

    private SpreadsheetFormat Workbook(bool template) => template ? OoxmlFormats.WorkbookTemplate : OoxmlFormats.Workbook;

    private PresentationFormat Presentation(bool template) => template ? OoxmlFormats.PresentationTemplate : OoxmlFormats.Presentation;

    private TextDocumentFormat TextFormat(DocxFlavourKind kind) => kind switch
    {
        DocxFlavourKind.Template => OoxmlFormats.DocumentTemplate,
        DocxFlavourKind.MacroEnabled => OoxmlFormats.MacroEnabledDocument,
        _ => OoxmlFormats.Document,
    };
}

internal sealed class OpenXmlCodecFactory(IServiceProvider services)
{
    private readonly OpenXmlCharacterGuard _characters = new(new PulseOffice.Foundation.Text.XmlTextCharacters());

    private DocxComposer Docx => field ??= new DocxComposer(
        new PulseOffice.Documents.Styles.DirectFormatting(),
        services.GetRequiredService<PulseOffice.Documents.Styles.IDefaultStyleSheetFactory>(),
        services.GetRequiredService<SignatureLineImage>(),
        services.GetRequiredService<VectorFallback>(),
        _characters);

    public ISpreadsheetReader WorkbookReader(bool template) =>
        template ? new XlsxSpreadsheetReader(OoxmlFormats.WorkbookTemplate) : new XlsxSpreadsheetReader();

    public ISpreadsheetWriter WorkbookWriter(bool template) =>
        new XlsxSpreadsheetWriter(services.GetRequiredService<SignatureLineImage>(), services.GetRequiredService<VectorFallback>(), template, _characters);

    public IPresentationReader PresentationReader(bool template) => template
        ? new PptxReader(services.GetRequiredService<PulseOffice.Presentations.IThemeCatalog>(), services.GetRequiredService<PulseOffice.Presentations.IMasterFactory>(), PptxFlavour.Template)
        : ActivatorUtilities.CreateInstance<PptxReader>(services);

    public IPresentationWriter PresentationWriter(bool template) =>
        new PptxWriter(template ? PptxFlavour.Template : PptxFlavour.Presentation, services.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>(), _characters);

    public ITextDocumentReader TextReader(DocxFlavourKind kind) => Docx.Reader(Text(kind));

    public ITextDocumentWriter TextWriter(DocxFlavourKind kind) => Docx.Writer(Text(kind));

    private DocxFlavour Text(DocxFlavourKind kind) => kind switch
    {
        DocxFlavourKind.Template => DocxFlavour.Template,
        DocxFlavourKind.MacroEnabled => DocxFlavour.MacroEnabled,
        _ => DocxFlavour.Document,
    };
}

public enum DocxFlavourKind { Document, Template, MacroEnabled }
