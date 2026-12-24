using System.Globalization;
using DocumentFormat.OpenXml;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxParagraphMarkChanges
{
    private readonly RecordedMoments _moments = new();

    public W.TrackChangeType? Deletion(W.Paragraph paragraph) =>
        paragraph.ParagraphProperties?.ParagraphMarkRunProperties is { } mark
            ? (W.TrackChangeType?)mark.GetFirstChild<W.Deleted>() ?? mark.GetFirstChild<W.MoveFrom>()
            : null;

    public bool FlowsIntoParagraph(W.Paragraph paragraph)
    {
        OpenXmlElement current = paragraph;
        while (true)
        {
            var next = current.NextSibling();
            while (next is not null && !IsBlock(next)) next = next.NextSibling();
            if (next is not null) return FirstBlock(next) is W.Paragraph;
            if (current.Parent is not { } parent || parent is not (W.SdtContentBlock or W.SdtBlock or W.CustomXmlBlock)) return false;
            current = parent;
        }
    }

    private static bool IsBlock(OpenXmlElement element) => element is W.Paragraph or W.Table or W.SdtBlock or W.CustomXmlBlock or W.AltChunk;

    private static OpenXmlElement? FirstBlock(OpenXmlElement element) => element switch
    {
        W.SdtBlock sdt => sdt.SdtContentBlock?.ChildElements.FirstOrDefault(IsBlock) is { } inner ? FirstBlock(inner) : null,
        W.CustomXmlBlock custom => custom.ChildElements.FirstOrDefault(IsBlock) is { } inner ? FirstBlock(inner) : null,
        _ => element,
    };

    public W.TrackChangeType? Insertion(W.Paragraph paragraph) =>
        paragraph.ParagraphProperties?.ParagraphMarkRunProperties is { } mark
            ? (W.TrackChangeType?)mark.GetFirstChild<W.Inserted>() ?? mark.GetFirstChild<W.MoveTo>()
            : null;

    public string? MarkMoveId(W.Paragraph paragraph, W.TrackChangeType mark) => mark switch
    {
        W.MoveFrom => MoveId(MarkRangeName<W.MoveFromRangeStart>(paragraph, start => start.Name?.Value), mark.Author?.Value, mark.Date?.InnerText),
        W.MoveTo => MoveId(MarkRangeName<W.MoveToRangeStart>(paragraph, start => start.Name?.Value), mark.Author?.Value, mark.Date?.InnerText),
        _ => null,
    };

    public string MoveId(string? name, string? author, string? date) =>
        "move-" + (name is { Length: > 0 } ? name : (author ?? string.Empty) + "|" + Date(date).ToString("O", CultureInfo.InvariantCulture));

    public DateTimeOffset Date(string? value) =>
        _moments.Read(value) ?? DateTimeOffset.MinValue;

    public string? RangeName<TStart>(OpenXmlElement element, Func<TStart, string?> name) where TStart : OpenXmlElement
    {
        for (var node = element; node.Parent is not null; node = node.Parent)
        {
            foreach (var sibling in node.ElementsBefore().Reverse())
            {
                if (sibling is TStart start) return name(start);
                if (sibling.Descendants<TStart>().LastOrDefault() is { } inner) return name(inner);
            }
        }
        return null;
    }

    private string? MarkRangeName<TStart>(W.Paragraph paragraph, Func<TStart, string?> name) where TStart : OpenXmlElement =>
        paragraph.Descendants<TStart>().LastOrDefault() is { } inside ? name(inside) : RangeName(paragraph, name);
}
