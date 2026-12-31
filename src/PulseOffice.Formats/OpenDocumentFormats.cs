using PulseOffice.Sheets;

namespace PulseOffice.Formats;

public static class OpenDocumentFormats
{
    public static readonly SpreadsheetFormat Workbook = new()
    {
        Id = "ods",
        DisplayName = "OpenDocument Spreadsheet",
        Extensions = [".ods"],
        MimeType = "application/vnd.oasis.opendocument.spreadsheet",
        IsNative = true,
        Capabilities = FormatCapabilities.Formulas
                     | FormatCapabilities.MultipleSheets
                     | FormatCapabilities.CellFormatting
                     | FormatCapabilities.ConditionalFormatting
                     | FormatCapabilities.Charts
                     | FormatCapabilities.PivotTables
                     | FormatCapabilities.QueryBindings,
    };

    public static readonly SpreadsheetFormat WorkbookTemplate = Workbook with
    {
        Id = "ots",
        DisplayName = "OpenDocument Spreadsheet Template",
        Extensions = [".ots"],
        MimeType = "application/vnd.oasis.opendocument.spreadsheet-template",
        IsNative = false,
    };

    public static readonly SpreadsheetFormat FlatWorkbook = Workbook with
    {
        Id = "fods",
        DisplayName = "Flat OpenDocument Spreadsheet",
        Extensions = [".fods"],
        MimeType = "application/vnd.oasis.opendocument.spreadsheet-flat-xml",
        IsNative = false,
    };

    public static readonly SpreadsheetFormat ReadableWorkbook = Workbook with
    {
        Extensions = [".ods", ".fods", ".ots", ".sxc", ".stc"],
    };

    public static readonly PresentationFormat Presentation = new()
    {
        Id = "odp",
        DisplayName = "OpenDocument Presentation",
        Extensions = [".odp"],
        MimeType = "application/vnd.oasis.opendocument.presentation",
        IsNative = true,
    };

    public static readonly PresentationFormat PresentationTemplate = new()
    {
        Id = "otp",
        DisplayName = "OpenDocument Presentation Template",
        Extensions = [".otp"],
        MimeType = "application/vnd.oasis.opendocument.presentation-template",
        IsNative = false,
    };

    public static readonly PresentationFormat ReadablePresentation = new()
    {
        Id = "odp",
        DisplayName = "OpenDocument Presentation",
        Extensions = [".odp", ".fodp", ".otp", ".sxi", ".sti"],
        MimeType = "application/vnd.oasis.opendocument.presentation",
        IsNative = true,
    };

    public static readonly PresentationFormat FlatPresentation = new()
    {
        Id = "fodp",
        DisplayName = "Flat OpenDocument Presentation",
        Extensions = [".fodp"],
        MimeType = "application/vnd.oasis.opendocument.presentation-flat-xml",
        IsNative = false,
    };

    public static readonly TextDocumentFormat Text = new()
    {
        Id = "odt",
        DisplayName = "OpenDocument Text",
        Extensions = [".odt"],
        MimeType = "application/vnd.oasis.opendocument.text",
        IsNative = true,
    };

    public static readonly TextDocumentFormat ReadableText = new()
    {
        Id = "odt",
        DisplayName = "OpenDocument Text",
        Extensions = [".odt", ".fodt", ".ott", ".odm", ".sxw", ".stw", ".sxg"],
        MimeType = "application/vnd.oasis.opendocument.text",
        IsNative = true,
    };

    public static readonly TextDocumentFormat TextTemplate = new()
    {
        Id = "ott",
        DisplayName = "OpenDocument Text Template",
        Extensions = [".ott"],
        MimeType = "application/vnd.oasis.opendocument.text-template",
        IsNative = false,
    };

    public static readonly TextDocumentFormat TextMaster = new()
    {
        Id = "odm",
        DisplayName = "OpenDocument Master Document",
        Extensions = [".odm"],
        MimeType = "application/vnd.oasis.opendocument.text-master",
        IsNative = false,
    };

    public static readonly TextDocumentFormat FlatText = new()
    {
        Id = "fodt",
        DisplayName = "Flat OpenDocument Text",
        Extensions = [".fodt"],
        MimeType = "application/vnd.oasis.opendocument.text-flat-xml",
        IsNative = false,
    };
}
