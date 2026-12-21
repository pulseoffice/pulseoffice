using System.Xml.Linq;
using PulseOffice.Document.Embedding;

namespace PulseOffice.Formats.Odf;

public sealed class OdfRangeLinkCodec
{
    private static readonly XNamespace Office = OdfPackage.Namespaces.Office;

    public const string Application = "soffice";

    public static readonly XNamespace Pulse = "urn:pulseoffice:range-link";

    public XElement DdeSource(SheetRangeLink link, string name)
    {
        ArgumentNullException.ThrowIfNull(link);
        return new XElement(Office + "dde-source",
            new XAttribute(Office + "name", name),
            new XAttribute(Office + "dde-application", Application),
            new XAttribute(Office + "dde-topic", Topic(link.Source)),
            new XAttribute(Office + "dde-item", Item(link)),
            new XAttribute(Office + "automatic-update", link.Refresh.IsAutomatic ? "true" : "false"),
            link.Refresh.IsAutomatic || link.Digest is not null ? new XAttribute(XNamespace.Xmlns + "prl", Pulse) : null,
            State(link));
    }

    public SheetRangeLink? FromDde(XElement? source)
    {
        if (source is null || (string?)source.Attribute(Office + "dde-topic") is not { Length: > 0 } topic
            || (string?)source.Attribute(Office + "dde-item") is not { Length: > 0 } item) return null;
        return Stated(Parse(SourcePath(topic), item), source);
    }

    public XElement Mark(XElement node, EmbeddedObject content)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(content);
        if (content.RangeLink is { } link)
            foreach (var attribute in Attributes(link)) node.SetAttributeValue(attribute.Name, attribute.Value);
        return node;
    }

    public EmbeddedObject Read(EmbeddedObject content, XElement node)
    {
        ArgumentNullException.ThrowIfNull(content);
        return FromAttributes(node) is { } link ? content with { RangeLink = link } : content;
    }

    private IEnumerable<XAttribute> State(SheetRangeLink link)
    {
        if (link.Refresh.IsAutomatic) yield return new XAttribute(Pulse + "refresh", link.Refresh.Token);
        if (link.Digest is { Length: > 0 } digest) yield return new XAttribute(Pulse + "digest", digest);
    }

    private SheetRangeLink? Stated(SheetRangeLink? link, XElement element)
    {
        if (link is null) return null;
        var refresh = (string?)element.Attribute(Pulse + "refresh") is { } token ? RangeLinkRefresh.Parse(token)
            : (string?)element.Attribute(Office + "automatic-update") == "true" ? RangeLinkRefresh.OnOpen
            : RangeLinkRefresh.Manual;
        return link with { Refresh = refresh, Digest = (string?)element.Attribute(Pulse + "digest") };
    }

    public IEnumerable<XAttribute> Attributes(SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        yield return new XAttribute(XNamespace.Xmlns + "prl", Pulse);
        yield return new XAttribute(Pulse + "source", Topic(link.Source));
        yield return new XAttribute(Pulse + "item", Item(link));
        foreach (var attribute in State(link)) yield return attribute;
    }

    public SheetRangeLink? FromAttributes(XElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (string?)element.Attribute(Pulse + "source") is { Length: > 0 } source && (string?)element.Attribute(Pulse + "item") is { Length: > 0 } item
            ? Stated(Parse(SourcePath(source), item), element)
            : null;
    }

    public string Item(SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        var plain = link.Sheet.All(char.IsLetterOrDigit) && !char.IsDigit(link.Sheet[0]);
        return (plain ? link.Sheet : "'" + link.Sheet.Replace("'", "''", StringComparison.Ordinal) + "'") + "." + link.Range;
    }

    public SheetRangeLink? Parse(string source, string item)
    {
        ArgumentNullException.ThrowIfNull(item);
        string sheet;
        string rest;
        if (item.StartsWith('\''))
        {
            var close = 1;
            while (true)
            {
                close = item.IndexOf('\'', close);
                if (close < 0) return null;
                if (close + 1 < item.Length && item[close + 1] == '\'') { close += 2; continue; }
                break;
            }
            sheet = item[1..close].Replace("''", "'", StringComparison.Ordinal);
            rest = item[(close + 1)..];
        }
        else
        {
            var dot = item.LastIndexOf('.');
            if (dot <= 0) return null;
            sheet = item[..dot];
            rest = item[dot..];
        }
        if (!rest.StartsWith('.') || rest.Length < 2) return null;
        var link = new SheetRangeLink(source, sheet, rest[1..].Replace("$", string.Empty, StringComparison.Ordinal));
        return link.IsComplete ? link : null;
    }

    private static string Topic(string path) =>
        Path.IsPathRooted(path) ? new Uri(path).AbsoluteUri : path;

    private static string SourcePath(string topic) =>
        Uri.TryCreate(topic, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : topic;
}
