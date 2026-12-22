using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Cex = DocumentFormat.OpenXml.Office2021.Word.CommentsExt;
using Cid = DocumentFormat.OpenXml.Office2019.Word.Cid;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxUtcDates(TimeZoneInfo? zone = null)
{
    private const string WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string UtcNamespace = "http://schemas.microsoft.com/office/word/2023/wordml/word16du";
    private const string UtcPrefix = "w16du";
    private const string CompatibilityNamespace = "http://schemas.openxmlformats.org/markup-compatibility/2006";

    private readonly RecordedMoments _moments = new(TimeZoneInfo.Utc);

    private TimeZoneInfo Zone => zone ?? TimeZoneInfo.Local;

    public void Settle(MainDocumentPart main)
    {
        ArgumentNullException.ThrowIfNull(main);
        foreach (var root in Roots(main))
            foreach (var element in root.Descendants().Prepend(root))
            {
                if (Attribute(element, WordNamespace, "date") is not { } written) continue;
                var utc = Attribute(element, UtcNamespace, "dateUtc") is { Length: > 0 } recorded ? recorded : FromWallTime(written);
                if (utc is not null) element.SetAttribute(new OpenXmlAttribute("w", "date", WordNamespace, utc));
            }
        SettleComments(main);
    }

    public void Mark(MainDocumentPart main)
    {
        ArgumentNullException.ThrowIfNull(main);
        foreach (var root in Roots(main))
        {
            var marked = false;
            foreach (var element in root.Descendants().Prepend(root))
            {
                if (Attribute(element, WordNamespace, "date") is not { } written || _moments.Read(written) is not { } moment) continue;
                var utc = moment.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);
                var local = TimeZoneInfo.ConvertTime(moment, Zone).DateTime.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);
                element.SetAttribute(new OpenXmlAttribute("w", "date", WordNamespace, local));
                element.SetAttribute(new OpenXmlAttribute(UtcPrefix, "dateUtc", UtcNamespace, utc));
                marked = true;
            }

            if (marked) Declare(root);
        }
    }

    private string? FromWallTime(string written)
    {
        var text = written.Trim();
        if (text.EndsWith('Z') || text.EndsWith('z')) text = text[..^1];
        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var wall) || wall.Kind != DateTimeKind.Unspecified) return null;
        if (Zone.IsInvalidTime(wall)) return null;
        return TimeZoneInfo.ConvertTimeToUtc(wall, Zone).ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    private void SettleComments(MainDocumentPart main)
    {
        if (main.WordprocessingCommentsPart?.Comments is not { } comments
            || main.WordCommentsExtensiblePart?.CommentsExtensible is not { } extensible
            || main.WordprocessingCommentsIdsPart?.CommentsIds is not { } ids) return;
        var dates = extensible.Elements<Cex.CommentExtensible>()
            .Where(entry => entry.DurableId?.Value is not null && entry.DateUtc is { HasValue: true })
            .GroupBy(entry => entry.DurableId!.Value!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().DateUtc!.Value, StringComparer.OrdinalIgnoreCase);
        var durable = ids.Elements<Cid.CommentId>()
            .Where(entry => entry.ParaId?.Value is not null && entry.DurableId?.Value is not null)
            .GroupBy(entry => entry.ParaId!.Value!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().DurableId!.Value!, StringComparer.OrdinalIgnoreCase);
        foreach (var comment in comments.Elements<W.Comment>())
        {
            if (comment.Elements<W.Paragraph>().LastOrDefault()?.ParagraphId?.Value is not { } paraId
                || !durable.TryGetValue(paraId, out var key) || !dates.TryGetValue(key, out var date)) continue;
            comment.SetAttribute(new OpenXmlAttribute("w", "date", WordNamespace,
                DateTime.SpecifyKind(date, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture)));
        }
    }

    private static IEnumerable<OpenXmlPartRootElement> Roots(MainDocumentPart main)
    {
        if (main.Document is { } document) yield return document;
        foreach (var header in main.HeaderParts) if (header.Header is { } root) yield return root;
        foreach (var footer in main.FooterParts) if (footer.Footer is { } root) yield return root;
        if (main.FootnotesPart?.Footnotes is { } footnotes) yield return footnotes;
        if (main.EndnotesPart?.Endnotes is { } endnotes) yield return endnotes;
        if (main.WordprocessingCommentsPart?.Comments is { } comments) yield return comments;
    }

    private static string? Attribute(OpenXmlElement element, string ns, string name)
    {
        if (!element.HasAttributes) return null;
        foreach (var attribute in element.GetAttributes())
            if (attribute.LocalName == name && attribute.NamespaceUri == ns) return attribute.Value;
        return null;
    }

    private static void Declare(OpenXmlPartRootElement root)
    {
        if (root.LookupPrefix(UtcNamespace) is null) root.AddNamespaceDeclaration(UtcPrefix, UtcNamespace);
        if (root.LookupPrefix(CompatibilityNamespace) is null) root.AddNamespaceDeclaration("mc", CompatibilityNamespace);
        var ignorable = root.MCAttributes?.Ignorable?.Value;
        if (ignorable?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(UtcPrefix) == true) return;
        root.MCAttributes ??= new MarkupCompatibilityAttributes();
        root.MCAttributes.Ignorable = string.IsNullOrEmpty(ignorable) ? UtcPrefix : ignorable + " " + UtcPrefix;
    }
}
