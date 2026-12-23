using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;

namespace PulseOffice.Documents.Protection;

public interface IEditingExceptions
{
    bool Covers(TextDocument document, string paragraphId);

    IReadOnlySet<string> Covered(TextDocument document);

    bool Covers(TextDocument document, DocumentRange range);

    IReadOnlyDictionary<string, IReadOnlyList<(int Start, int End)>> Spans(TextDocument document);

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

    public bool Covers(TextDocument document, DocumentRange range)
    {
        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (from, to) in Ranges(document, order))
            if (order.TryGetValue(range.Start.ParagraphId, out var start) && order.TryGetValue(range.End.ParagraphId, out var end)
                && Before(from, (start, range.Start.Offset)) && Before((end, range.End.Offset), to))
                return true;
        return false;
    }

    public IReadOnlyDictionary<string, IReadOnlyList<(int Start, int End)>> Spans(TextDocument document)
    {
        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        var ranges = Ranges(document, order);
        var paragraphs = tree.Paragraphs(document.Body).ToList();
        var spans = new Dictionary<string, List<(int Start, int End)>>(StringComparer.Ordinal);
        foreach (var (from, to) in ranges)
            for (var index = from.Paragraph; index <= to.Paragraph && index < paragraphs.Count; index++)
            {
                var paragraph = paragraphs[index];
                var start = index == from.Paragraph ? from.Offset : 0;
                var end = index == to.Paragraph ? to.Offset : paragraph.Length + 1;
                if (!spans.TryGetValue(paragraph.Id, out var list)) spans[paragraph.Id] = list = [];
                list.Add((start, end));
            }
        return spans.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(int Start, int End)>)pair.Value, StringComparer.Ordinal);
    }

    private List<((int Paragraph, int Offset) From, (int Paragraph, int Offset) To)> Ranges(TextDocument document, Dictionary<string, int> order)
    {
        var open = new Dictionary<string, (int Paragraph, int Offset)>(StringComparer.Ordinal);
        var ranges = new List<((int Paragraph, int Offset) From, (int Paragraph, int Offset) To)>();
        var index = 0;
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            order[paragraph.Id] = index;
            foreach (var mark in paragraph.Marks.OfType<EditableRangeMark>().Where(mark => mark.ForEveryone).OrderBy(mark => mark.Offset).ThenBy(mark => mark.Edge == MarkEdge.End ? 1 : 0))
            {
                if (mark.Edge == MarkEdge.Start) open[mark.RangeId] = (index, mark.Offset);
                else if (mark.Edge == MarkEdge.End && open.Remove(mark.RangeId, out var from)) ranges.Add((from, (index, mark.Offset)));
            }
            index++;
        }
        ranges.AddRange(open.Values.Select(from => (from, (int.MaxValue, int.MaxValue))));
        return ranges;
    }

    private static bool Before((int Paragraph, int Offset) first, (int Paragraph, int Offset) second) =>
        first.Paragraph < second.Paragraph || (first.Paragraph == second.Paragraph && first.Offset <= second.Offset);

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
