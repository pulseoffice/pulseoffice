using PulseOffice.Documents.Blocks;

namespace PulseOffice.Documents.Controls;

public interface ICountedText
{
    IEnumerable<string> Of(TextDocument document, IEnumerable<ParagraphBlock> paragraphs);
}

public sealed class CountedText(IContentControlCatalog catalog) : ICountedText
{
    public IEnumerable<string> Of(TextDocument document, IEnumerable<ParagraphBlock> paragraphs)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(paragraphs);
        var placeholders = catalog.All(document)
            .Where(span => span.Control.ShowingPlaceholder && span.InOneParagraph)
            .ToLookup(span => span.Start.ParagraphId, StringComparer.Ordinal);
        return paragraphs.Select(paragraph => Without(paragraph.Text, placeholders[paragraph.Id]));
    }

    private string Without(string text, IEnumerable<ContentControlSpan> spans)
    {
        foreach (var span in spans.OrderByDescending(span => span.Start.Offset))
        {
            var start = Math.Clamp(span.Start.Offset, 0, text.Length);
            var end = Math.Clamp(span.End.Offset, start, text.Length);
            text = string.Concat(text.AsSpan(0, start), " ", text.AsSpan(end));
        }
        return text;
    }
}
