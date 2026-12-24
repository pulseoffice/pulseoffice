using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Clipboard;

namespace PulseOffice.Documents.UI.Editing;

public interface ISelectionText
{
    string Of(TextDocument document, DocumentRange range);

    string Of(TextDocument document, IReadOnlyList<DocumentRange> lines);

    DocumentFragment Fragment(TextDocument document, IReadOnlyList<DocumentRange> lines);
}

public sealed class SelectionText(IParagraphOrder order, IStoryCatalog stories) : ISelectionText
{
    public string Of(TextDocument document, DocumentRange range)
    {
        ArgumentNullException.ThrowIfNull(document);
        return string.Join('\n', order.Between(document, range.Start, range.End).Select(paragraph =>
        {
            var from = paragraph.Id == range.Start.ParagraphId ? range.Start.Offset : 0;
            var to = paragraph.Id == range.End.ParagraphId ? range.End.Offset : paragraph.Length;
            return paragraph.Text[Math.Min(from, paragraph.Length)..Math.Clamp(to, from, paragraph.Length)].Replace('\u2028', '\n');
        }));
    }

    public string Of(TextDocument document, IReadOnlyList<DocumentRange> lines) => string.Join('\n', Lines(document, lines));

    public DocumentFragment Fragment(TextDocument document, IReadOnlyList<DocumentRange> lines) =>
        new(new BlockContainer(Lines(document, lines).Select((line, index) => new ParagraphBlock("block" + index, line))), document.Styles, [], [], []);

    private IEnumerable<string> Lines(TextDocument document, IReadOnlyList<DocumentRange> lines) =>
        lines.Select(range =>
        {
            var text = stories.Find(document, range.Start.ParagraphId).Paragraph.Text;
            return text[Math.Min(range.Start.Offset, text.Length)..Math.Min(range.End.Offset, text.Length)];
        });
}
