namespace PulseOffice.Formats.OpenXml;

public static class OoxmlFormats
{
    public static readonly PresentationFormat Presentation = new()
    {
        Id = "pptx",
        DisplayName = "PowerPoint Presentation",
        Extensions = [".pptx"],
        MimeType = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        IsNative = false,
    };

    public static readonly PresentationFormat PresentationTemplate = new()
    {
        Id = "potx",
        DisplayName = "PowerPoint Template",
        Extensions = [".potx"],
        MimeType = "application/vnd.openxmlformats-officedocument.presentationml.template",
        IsNative = false,
    };

    public static readonly TextDocumentFormat Document = new()
    {
        Id = "docx",
        DisplayName = "Word Document",
        Extensions = [".docx"],
        MimeType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    };

    public static readonly TextDocumentFormat DocumentTemplate = new()
    {
        Id = "dotx",
        DisplayName = "Word Template",
        Extensions = [".dotx"],
        MimeType = "application/vnd.openxmlformats-officedocument.wordprocessingml.template",
    };

    public static readonly TextDocumentFormat MacroEnabledDocument = new()
    {
        Id = "docm",
        DisplayName = "Word Macro-Enabled Document",
        Extensions = [".docm"],
        MimeType = "application/vnd.ms-word.document.macroEnabled.12",
    };
}
