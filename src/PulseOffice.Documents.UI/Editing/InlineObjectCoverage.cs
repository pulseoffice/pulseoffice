using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;

namespace PulseOffice.Documents.UI.Editing;

public interface IInlineObjectCoverage
{
    bool Covers(int objectOffset, int from, int to);

    IReadOnlyList<string> CoveredBy(TextDocument document, DocumentRange range);

    IReadOnlyList<string> NotesAtEdges(TextDocument document, DocumentRange range);
}

public sealed class InlineObjectCoverage(IParagraphOrder order) : IInlineObjectCoverage
{
    public bool Covers(int objectOffset, int from, int to) => (from == 0 || objectOffset > from) && objectOffset <= to;

    public IReadOnlyList<string> CoveredBy(TextDocument document, DocumentRange range)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (range.IsCollapsed) return [];
        var covered = new List<string>();
        foreach (var paragraph in order.Between(document, range.Start, range.End))
        {
            var from = paragraph.Id == range.Start.ParagraphId ? range.Start.Offset : 0;
            var to = paragraph.Id == range.End.ParagraphId ? range.End.Offset : paragraph.Length;
            covered.AddRange(paragraph.Marks.OfType<ObjectMark>()
                .Where(mark => Covers(mark.Offset, from, to) && document.Objects.Find(mark.ObjectId)?.Anchor is PulseOffice.Documents.Objects.AsCharacterAnchor)
                .Select(mark => mark.ObjectId));
        }
        return covered;
    }

    public IReadOnlyList<string> NotesAtEdges(TextDocument document, DocumentRange range)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (range.IsCollapsed) return [];
        var notes = new List<string>();
        foreach (var paragraph in order.Between(document, range.Start, range.End))
        {
            var from = paragraph.Id == range.Start.ParagraphId ? range.Start.Offset : 0;
            var to = paragraph.Id == range.End.ParagraphId ? range.End.Offset : paragraph.Length;
            if (to <= from && paragraph.Length > 0) continue;
            notes.AddRange(paragraph.Marks.OfType<NoteMark>().Where(mark => Covers(mark.Offset, from, to) && (mark.Offset == from || mark.Offset == to)).Select(mark => mark.NoteId));
        }
        return notes;
    }
}
