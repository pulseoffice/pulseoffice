using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.Odf.Odt;

namespace PulseOffice.Desktop.Composition;

public enum OpenDocumentKind { Document, Template, Flat, Master }

public sealed class OpenDocumentCodecs(IServiceProvider services)
{
    private readonly OpenDocumentCodecFactory _factory = new(services);

    public ISpreadsheetReader WorkbookReader() =>
        new DeferredSpreadsheetReader(OpenDocumentFormats.ReadableWorkbook, _factory.WorkbookReader);

    public ISpreadsheetWriter WorkbookWriter(OpenDocumentKind kind) => new DeferredSpreadsheetWriter(kind switch
    {
        OpenDocumentKind.Template => OpenDocumentFormats.WorkbookTemplate,
        OpenDocumentKind.Flat => OpenDocumentFormats.FlatWorkbook,
        _ => OpenDocumentFormats.Workbook,
    }, () => _factory.WorkbookWriter(kind));

    public IPresentationReader PresentationReader() =>
        new DeferredPresentationReader(OpenDocumentFormats.ReadablePresentation, _factory.PresentationReader);

    public IPresentationWriter PresentationWriter(OpenDocumentKind kind) => new DeferredPresentationWriter(kind switch
    {
        OpenDocumentKind.Template => OpenDocumentFormats.PresentationTemplate,
        OpenDocumentKind.Flat => OpenDocumentFormats.FlatPresentation,
        _ => OpenDocumentFormats.Presentation,
    }, () => _factory.PresentationWriter(kind));

    public ITextDocumentReader TextReader() =>
        new DeferredTextDocumentReader(OpenDocumentFormats.ReadableText, _factory.TextReader);

    public ITextDocumentWriter TextWriter(OpenDocumentKind kind) => new DeferredTextDocumentWriter(kind switch
    {
        OpenDocumentKind.Template => OpenDocumentFormats.TextTemplate,
        OpenDocumentKind.Master => OpenDocumentFormats.TextMaster,
        OpenDocumentKind.Flat => OpenDocumentFormats.FlatText,
        _ => OpenDocumentFormats.Text,
    }, () => _factory.TextWriter(kind));
}

internal sealed class OpenDocumentCodecFactory(IServiceProvider services)
{
    private readonly Func<Stream> _overflow = () => services.GetRequiredService<PulseOffice.Platform.IPrivateSpool>().Create();

    public ISpreadsheetReader WorkbookReader() => new OdsSpreadsheetReader();

    public ISpreadsheetWriter WorkbookWriter(OpenDocumentKind kind)
    {
        var writer = new OdsSpreadsheetWriter(kind == OpenDocumentKind.Template,
            services.GetRequiredService<SignatureLineImage>(), services.GetRequiredService<VectorFallback>(), new OverflowContentSpool(_overflow, OverflowContentSpool.DefaultThreshold));
        return kind == OpenDocumentKind.Flat ? new FlatOdsSpreadsheetWriter(writer) : writer;
    }

    public IPresentationReader PresentationReader() => ActivatorUtilities.CreateInstance<OdpReader>(services);

    public IPresentationWriter PresentationWriter(OpenDocumentKind kind)
    {
        var writer = new OdpWriter(kind == OpenDocumentKind.Template, services.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>());
        return kind == OpenDocumentKind.Flat ? new FlatOdpWriter(writer) : writer;
    }

    public ITextDocumentReader TextReader() => ActivatorUtilities.CreateInstance<OdtReader>(services);

    public ITextDocumentWriter TextWriter(OpenDocumentKind kind)
    {
        var writer = new OdtWriter(kind switch
        {
            OpenDocumentKind.Template => OdtFlavour.Template,
            OpenDocumentKind.Master => OdtFlavour.Master,
            _ => null,
        }, services.GetRequiredService<SignatureLineImage>(), services.GetRequiredService<PulseOffice.Documents.Annotations.INotePages>());
        return kind == OpenDocumentKind.Flat ? new FlatOdtWriter(writer) : writer;
    }
}
