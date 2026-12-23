using DocumentFormat.OpenXml;

namespace PulseOffice.Formats.OpenXml;

public sealed record PptxFlavour(PresentationFormat Format, PresentationDocumentType Type)
{
    public static readonly PptxFlavour Presentation = new(OoxmlFormats.Presentation, PresentationDocumentType.Presentation);

    public static readonly PptxFlavour Template = new(OoxmlFormats.PresentationTemplate, PresentationDocumentType.Template);
}
