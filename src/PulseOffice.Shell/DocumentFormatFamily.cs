namespace PulseOffice.Shell;

public interface IDocumentFormatFamily
{
    string Of(string? path);

    bool IsTemplate(string? path);

    bool IsOpenDocument(string? path);
}

public sealed class DocumentFormatFamily(IDefaultSaveFormat defaults) : IDocumentFormatFamily
{
    private const string OpenDocument = "ODF";
    private const string OfficeOpenXml = "OOXML";

    private readonly HashSet<string> _openDocument = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ods", ".odt", ".odp", ".ots", ".ott", ".otp", ".fods", ".fodt", ".fodp",
    };

    private readonly HashSet<string> _officeOpenXml = new(StringComparer.OrdinalIgnoreCase)
    {
        ".xlsx", ".xlsm", ".xltx", ".xltm", ".docx", ".docm", ".dotx", ".dotm", ".pptx", ".pptm", ".potx", ".potm",
    };

    public string Of(string? path)
    {
        if (string.IsNullOrEmpty(path)) return defaults.PrefersOfficeOpenXml ? OfficeOpenXml : OpenDocument;
        var extension = Path.GetExtension(path);
        if (_openDocument.Contains(extension)) return OpenDocument;
        if (_officeOpenXml.Contains(extension)) return OfficeOpenXml;
        return extension.Length > 1 ? extension[1..].ToUpperInvariant() : OpenDocument;
    }

    private readonly HashSet<string> _templates = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ots", ".ott", ".otp", ".xltx", ".xltm", ".dotx", ".dotm", ".potx", ".potm",
    };

    public bool IsOpenDocument(string? path) => Of(path) == OpenDocument;

    public bool IsTemplate(string? path) => !string.IsNullOrEmpty(path) && _templates.Contains(Path.GetExtension(path));
}
