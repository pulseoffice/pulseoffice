using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;

namespace PulseOffice.Documents.Protection;

public interface IEditingExceptions
{
    bool Covers(TextDocument document, string paragraphId);

    IReadOnlySet<string> Covered(TextDocument document);

    string? Around(TextDocument document, DocumentPosition at);

    DocumentEdit Add(TextDocument document, UndoStack history, DocumentRange range);

    DocumentEdit Remove(TextDocument document, UndoStack history, string rangeId);
}

public sealed class EditingExceptions(IBlockTree tree, IStoryCatalog stories, IParagraphText text) : IEditingExceptions
{
    public bool Covers(TextDocument document, string paragraphId)
    {
        if (!tree.Paragraphs(document.Body).Any(paragraph => paragraph.Marks.Any(mark => mark is EditableRangeMark))) return false;
        var open = new HashSet<string>(StringComparer.Ordinal);
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            var ranges = paragraph.Marks.OfType<EditableRangeMark>().Where(mark => mark.ForEveryone).ToList();
            var touched = open.Count > 0 || ranges.Count > 0;
            if (paragraph.Id == paragraphId) return touched;
            foreach (var mark in ranges)
            {
                if (mark.Edge == MarkEdge.Start) open.Add(mark.RangeId);
                else if (mark.Edge == MarkEdge.End) open.Remove(mark.RangeId);
            }
        }
        return false;
    }

    public IReadOnlySet<string> Covered(TextDocument document)
    {
        var covered = new HashSet<string>(StringComparer.Ordinal);
        var open = new HashSet<string>(StringComparer.Ordinal);
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            var ranges = paragraph.Marks.OfType<EditableRangeMark>().Where(mark => mark.ForEveryone).ToList();
            if (open.Count > 0 || ranges.Count > 0) covered.Add(paragraph.Id);
            foreach (var mark in ranges)
            {
                if (mark.Edge == MarkEdge.Start) open.Add(mark.RangeId);
                else if (mark.Edge == MarkEdge.End) open.Remove(mark.RangeId);
            }
        }
        return covered;
    }

    public string? Around(TextDocument document, DocumentPosition at)
    {
        var open = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            foreach (var mark in paragraph.Marks.OfType<EditableRangeMark>().OrderBy(mark => mark.Offset))
            {
                if (paragraph.Id == at.ParagraphId && mark.Offset > at.Offset) break;
                if (mark.Edge == MarkEdge.Start) open[mark.RangeId] = true;
                else if (mark.Edge == MarkEdge.End && !(paragraph.Id == at.ParagraphId && mark.Offset == at.Offset)) open.Remove(mark.RangeId);
            }
            if (paragraph.Id == at.ParagraphId) return open.Keys.LastOrDefault();
        }
        return null;
    }

    public DocumentEdit Add(TextDocument document, UndoStack history, DocumentRange range)
    {
        var recorder = new EditRecorder(document, "editing-exception");
        if (range.IsCollapsed) return recorder.Commit(history);
        var id = document.NextId("perm");
        var start = stories.Find(document, range.Start.ParagraphId).Paragraph;
        var end = stories.Find(document, range.End.ParagraphId).Paragraph;
        recorder.Touch(start).Touch(end);
        start.State = text.AddMark(start.State, new EditableRangeMark(range.Start.Offset, id, MarkEdge.Start));
        end.State = text.AddMark(end.State, new EditableRangeMark(range.End.Offset, id, MarkEdge.End));
        return recorder.Commit(history);
    }

    public DocumentEdit Remove(TextDocument document, UndoStack history, string rangeId)
    {
        var recorder = new EditRecorder(document, "editing-exception-remove");
        foreach (var paragraph in tree.Paragraphs(document.Body).Where(paragraph => paragraph.Marks.Any(mark => mark is EditableRangeMark range && range.RangeId == rangeId)).ToList())
        {
            recorder.Touch(paragraph);
            paragraph.Marks = [.. paragraph.Marks.Where(mark => mark is not EditableRangeMark range || range.RangeId != rangeId)];
        }
        return recorder.Commit(history);
    }
}
