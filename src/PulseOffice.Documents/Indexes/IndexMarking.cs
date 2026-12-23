using System.Globalization;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;

namespace PulseOffice.Documents.Indexes;

public sealed record ConcordanceEntry(string Search, IndexEntryMark Entry)
{
    public bool MatchCase { get; init; }

    public bool WholeWord { get; init; }
}

public interface IIndexMarking
{
    int MarkAll(TextDocument document, EditRecorder recorder, ConcordanceEntry entry);

    int Apply(TextDocument document, EditRecorder recorder, IReadOnlyList<ConcordanceEntry> entries);

    IReadOnlyList<ConcordanceEntry> Parse(string concordance);
}

public sealed class IndexMarking(IBlockTree tree) : IIndexMarking
{
    public int MarkAll(TextDocument document, EditRecorder recorder, ConcordanceEntry entry) => Apply(document, recorder, [entry]);

    public int Apply(TextDocument document, EditRecorder recorder, IReadOnlyList<ConcordanceEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(recorder);
        ArgumentNullException.ThrowIfNull(entries);
        var generated = tree.Blocks(document.Body).OfType<SectionBlock>().Where(section => section.IsIndex)
            .SelectMany(section => tree.Paragraphs(section.Content)).Select(paragraph => paragraph.Id).ToHashSet(StringComparer.Ordinal);
        var marked = 0;
        foreach (var paragraph in tree.Paragraphs(document.Body).Where(paragraph => !generated.Contains(paragraph.Id)).ToList())
        {
            var added = new List<InlineMark>();
            foreach (var entry in entries.Where(entry => entry.Search.Length > 0))
                foreach (var offset in Occurrences(paragraph.Text, entry))
                {
                    var mark = entry.Entry with { Offset = offset, Edge = MarkEdge.Point };
                    if (paragraph.Marks.Concat(added).OfType<IndexEntryMark>().Any(existing => existing.Offset == offset && existing.Key == mark.Key)) continue;
                    added.Add(mark);
                }
            if (added.Count == 0) continue;
            recorder.Touch(paragraph);
            paragraph.State = paragraph.State with { Marks = [.. paragraph.Marks, .. added] };
            marked += added.Count;
        }
        return marked;
    }

    public IReadOnlyList<ConcordanceEntry> Parse(string concordance)
    {
        ArgumentNullException.ThrowIfNull(concordance);
        var entries = new List<ConcordanceEntry>();
        foreach (var raw in concordance.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.Contains('\t', StringComparison.Ordinal) && !line.Contains(';', StringComparison.Ordinal)) entries.Add(TwoColumns(line.Split('\t')));
            else if (Separated(line.Split(';')) is { } separated) entries.Add(separated);
        }
        return entries;
    }

    private ConcordanceEntry TwoColumns(string[] columns)
    {
        var search = columns[0].Trim();
        var path = (columns.Length > 1 && columns[1].Trim().Length > 0 ? columns[1] : search).Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new ConcordanceEntry(search, Mark(path)) { MatchCase = true };
    }

    private ConcordanceEntry? Separated(string[] fields)
    {
        string Field(int index) => index < fields.Length ? fields[index].Trim() : string.Empty;
        var search = Field(0);
        if (search.Length == 0) return null;
        var entry = Field(1).Length > 0 ? Field(1) : search;
        string[] path = [.. new[] { Field(2), Field(3) }.Where(key => key.Length > 0), entry];
        return new ConcordanceEntry(search, Mark(path)) { MatchCase = Field(4) == "1", WholeWord = Field(5) == "1" };
    }

    private IndexEntryMark Mark(IReadOnlyList<string> path) => new(0, path[^1], MarkEdge.Point)
    {
        Key1 = path.Count > 1 ? path[0] : null,
        Key2 = path.Count > 2 ? path[1] : null,
    };

    private IEnumerable<int> Occurrences(string text, ConcordanceEntry entry)
    {
        var comparison = entry.MatchCase ? StringComparison.Ordinal : StringComparison.CurrentCultureIgnoreCase;
        var at = text.IndexOf(entry.Search, comparison);
        while (at >= 0)
        {
            var end = at + entry.Search.Length;
            if (!entry.WholeWord || Boundary(text, at - 1) && Boundary(text, end)) yield return at;
            at = end < text.Length ? text.IndexOf(entry.Search, end, comparison) : -1;
        }
    }

    private bool Boundary(string text, int index) =>
        index < 0 || index >= text.Length || !char.IsLetterOrDigit(text[index]) && CharUnicodeInfo.GetUnicodeCategory(text[index]) != UnicodeCategory.ConnectorPunctuation;
}
