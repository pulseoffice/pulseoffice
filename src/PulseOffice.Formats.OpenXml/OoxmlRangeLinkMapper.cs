using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using PulseOffice.Document.Embedding;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Formats.OpenXml;

public sealed class OoxmlRangeLinkMapper
{
    public const string ProgId = "Excel.Sheet.12";
    public const string OleRelationship = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/oleObject";
    private const string Uri = "{0B9C5E37-6D2A-4F18-9C41-52E7A8D3B6F0}";
    private const string Namespace = "urn:pulseoffice:range-link";
    private const string Element = "rangeLink";
    private const string DrawingNamespace = "http://schemas.openxmlformats.org/drawingml/2006/main";

    private readonly LinkedFiles _files = new();
    private readonly Regex _item = new(@"^(?<sheet>.+)!R(?<top>\d{1,7})C(?<left>\d{1,5})(:R(?<bottom>\d{1,7})C(?<right>\d{1,5}))?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private readonly Regex _instruction = new(@"^\s*LINK\s+Excel\.\S+\s+(""(?<source>[^""]+)""|(?<source>\S+))\s+(""(?<item>[^""]+)""|(?<item>[^\s\\]\S*))(?<switches>.*)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    public void Mark(OpenXmlElement properties, SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var extensions = properties.ChildElements.FirstOrDefault(child => child.LocalName == "extLst");
        if (extensions is null) properties.AppendChild(extensions = new OpenXmlUnknownElement("a", "extLst", DrawingNamespace));
        var extension = new OpenXmlUnknownElement("a", "ext", DrawingNamespace);
        extension.SetAttribute(new OpenXmlAttribute("uri", string.Empty, Uri));
        var value = new OpenXmlUnknownElement("prl", Element, Namespace);
        Fill(value, link);
        extension.AppendChild(value);
        extensions.AppendChild(extension);
    }

    public SheetRangeLink? Read(OpenXmlElement node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Descendants().FirstOrDefault(child => child.LocalName == Element && child.NamespaceUri == Namespace) is { } value ? From(value) : null;
    }

    public void Fill(OpenXmlElement element, SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(link);
        void Set(string name, string value) => element.SetAttribute(new OpenXmlAttribute(name, string.Empty, value));
        Set("source", link.Source);
        Set("sheet", link.Sheet);
        Set("range", link.Range);
        if (link.Refresh.IsAutomatic) Set("refresh", link.Refresh.Token);
        if (link.Digest is { Length: > 0 } digest) Set("digest", digest);
    }

    public SheetRangeLink? From(OpenXmlElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var attributes = element.GetAttributes();
        string? Value(string name) => attributes.FirstOrDefault(attribute => attribute.LocalName == name).Value;
        var link = new SheetRangeLink(Value("source") ?? string.Empty, Value("sheet") ?? string.Empty, Value("range") ?? string.Empty)
        {
            Refresh = RangeLinkRefresh.Parse(Value("refresh")),
            Digest = Value("digest"),
        };
        return link.IsComplete ? link : null;
    }

    public string? Target(SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return Item(link) is { } item ? _files.ToHref(link.Source) + "!" + System.Uri.EscapeDataString(item).Replace("%21", "!", StringComparison.Ordinal).Replace("%3A", ":", StringComparison.Ordinal) : null;
    }

    public SheetRangeLink? FromTarget(string target, bool automatic)
    {
        ArgumentNullException.ThrowIfNull(target);
        var text = System.Uri.UnescapeDataString(target);
        var range = text.LastIndexOf('!');
        var sheet = range <= 0 ? -1 : text.LastIndexOf('!', range - 1);
        return sheet <= 0 ? null : Parse(_files.ToPath(text[..sheet]) ?? text[..sheet], text[(sheet + 1)..], automatic);
    }

    public string? Instruction(SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (Item(link) is not { } item || link.Source.Contains('"', StringComparison.Ordinal) || item.Contains('"', StringComparison.Ordinal)) return null;
        var source = link.Source.Replace("\\", "\\\\", StringComparison.Ordinal);
        return $" LINK {ProgId} \"{source}\" \"{item}\" {(link.Refresh.IsAutomatic ? "\\a " : string.Empty)}\\p ";
    }

    public SheetRangeLink? FromInstruction(string? instruction)
    {
        if (instruction is null || _instruction.Match(instruction) is not { Success: true } match) return null;
        var source = match.Groups["source"].Value.Replace("\\\\", "\\", StringComparison.Ordinal);
        return Parse(_files.ToPath(source) ?? source, match.Groups["item"].Value, match.Groups["switches"].Value.Contains("\\a", StringComparison.OrdinalIgnoreCase));
    }

    private string? Item(SheetRangeLink link) =>
        CellRange.TryParseA1(link.Range, out var range)
            ? string.Create(CultureInfo.InvariantCulture, $"{link.Sheet}!R{range.Start.Row + 1}C{range.Start.Column + 1}:R{range.End.Row + 1}C{range.End.Column + 1}")
            : null;

    private SheetRangeLink? Parse(string source, string item, bool automatic)
    {
        if (_item.Match(item) is not { Success: true } match) return null;
        int Number(string group, int fallback) => match.Groups[group] is { Success: true } found ? int.Parse(found.Value, CultureInfo.InvariantCulture) - 1 : fallback;
        var (top, left) = (Number("top", 0), Number("left", 0));
        var (bottom, right) = (Number("bottom", top), Number("right", left));
        if (Math.Min(top, left) < 0 || bottom < top || right < left || bottom >= CellAddress.MaxRows || right >= CellAddress.MaxColumns) return null;
        var link = new SheetRangeLink(source, match.Groups["sheet"].Value.Trim('\''), new CellRange(new CellAddress(top, left), new CellAddress(bottom, right)).ToString())
        {
            Refresh = automatic ? RangeLinkRefresh.OnOpen : RangeLinkRefresh.Manual,
        };
        return link.IsComplete ? link : null;
    }
}
