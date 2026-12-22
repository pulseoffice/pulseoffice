namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxBuiltInStyles
{
    private readonly Dictionary<string, uint> _ids = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Default"] = 0,
        ["Note"] = 10,
        ["Warning"] = 11,
        ["Heading"] = 15,
        ["Heading 1"] = 16,
        ["Heading 2"] = 17,
        ["Good"] = 26,
        ["Bad"] = 27,
        ["Neutral"] = 28,
        ["Accent 1"] = 29,
        ["Accent 2"] = 33,
        ["Accent 3"] = 37,
        ["Footnote"] = 53,
    };

    public uint? IdOf(string name) => _ids.TryGetValue(name, out var id) ? id : null;

    public string? NameOf(uint id) => _ids.FirstOrDefault(pair => pair.Value == id).Key;
}
