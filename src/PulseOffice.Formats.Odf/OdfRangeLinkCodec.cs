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
            new XAttribute(Office + "automatic-update", "false"));
    }

    public SheetRangeLink? FromDde(XElement? source)
    {
        if (source is null || (string?)source.Attribute(Office + "dde-topic") is not { Length: > 0 } topic
            || (string?)source.Attribute(Office + "dde-item") is not { Length: > 0 } item) return null;
        return Parse(SourcePath(topic), item);
    }

    public IEnumerable<XAttribute> Attributes(SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        yield return new XAttribute(XNamespace.Xmlns + "prl", Pulse);
        yield return new XAttribute(Pulse + "source", Topic(link.Source));
        yield return new XAttribute(Pulse + "item", Item(link));
    }

    public SheetRangeLink? FromAttributes(XElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (string?)element.Attribute(Pulse + "source") is { Length: > 0 } source && (string?)element.Attribute(Pulse + "item") is { Length: > 0 } item
            ? Parse(SourcePath(source), item)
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
