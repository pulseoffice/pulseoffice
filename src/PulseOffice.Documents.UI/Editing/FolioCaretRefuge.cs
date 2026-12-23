using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.UI.Editing;

public sealed class FolioCaretRefuge(TextDocument document, FolioEditingServices services)
{
    private string? _noted;
    private int _index = -1;

    public ParagraphBlock FirstBodyParagraph() =>
        document.Body.Blocks.OfType<ParagraphBlock>().FirstOrDefault() ?? services.Stories.Paragraphs(document).First();

    public void Note(DocumentPosition caret)
    {
        if (caret.ParagraphId == _noted) return;
        _noted = caret.ParagraphId;
        _index = services.Order.IndexOf(document, caret.ParagraphId);
    }

    public DocumentPosition Clamp(DocumentPosition position)
    {
        if (services.Order.Contains(document, position.ParagraphId))
            return position with { Offset = Math.Clamp(position.Offset, 0, services.Stories.Find(document, position.ParagraphId).Paragraph.Length) };
        if (_index > 0 && services.Stories.Paragraphs(document).ElementAtOrDefault(_index - 1) is { } before)
            return new DocumentPosition(before.Id, before.Length);
        return new DocumentPosition(FirstBodyParagraph().Id, 0);
    }
}
