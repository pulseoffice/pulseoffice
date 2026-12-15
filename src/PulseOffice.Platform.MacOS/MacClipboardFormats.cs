using PulseOffice.Platform;

namespace PulseOffice.Platform.MacOS;

public sealed class MacClipboardFormats() : NamedClipboardFormats("public.html", "public.rtf")
{
    private readonly IReadOnlyDictionary<string, string> _types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["application/vnd.oasis.opendocument.spreadsheet"] = "org.oasis-open.opendocument.spreadsheet",
        ["application/vnd.oasis.opendocument.text"] = "org.oasis-open.opendocument.text",
        ["application/vnd.oasis.opendocument.presentation"] = "org.oasis-open.opendocument.presentation",
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = "org.openxmlformats.spreadsheetml.sheet",
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = "org.openxmlformats.wordprocessingml.document",
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = "org.openxmlformats.presentationml.presentation",
    };

    public override string StandardPackageFormat(string mediaType) =>
        _types.TryGetValue(mediaType ?? string.Empty, out var type) ? type : base.StandardPackageFormat(mediaType!);
}
