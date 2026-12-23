using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.UI.Editing;

public interface IParagraphOrder
{
    int Compare(TextDocument document, DocumentPosition first, DocumentPosition second);

    IReadOnlyList<ParagraphBlock> Between(TextDocument document, DocumentPosition start, DocumentPosition end);

    IReadOnlyList<ParagraphBlock> StoryOf(TextDocument document, string paragraphId);

    bool Contains(TextDocument document, string paragraphId);

    int IndexOf(TextDocument document, string paragraphId);

    IReadOnlyDictionary<string, int> Indexes(TextDocument document);
}

public sealed class ParagraphOrder(IStoryCatalog stories, IBlockTree tree) : IParagraphOrder
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextDocument, Snapshot> _snapshots = new();

    public int Compare(TextDocument document, DocumentPosition first, DocumentPosition second)
    {
        var order = IndexOf(document, first.ParagraphId).CompareTo(IndexOf(document, second.ParagraphId));
        return order != 0 ? order : first.Offset.CompareTo(second.Offset);
    }

    public IReadOnlyList<ParagraphBlock> Between(TextDocument document, DocumentPosition start, DocumentPosition end)
    {
        var from = IndexOf(document, start.ParagraphId);
        var to = IndexOf(document, end.ParagraphId);
        if (from < 0 || to < 0 || to < from) return [];
        return Current(document).Paragraphs.GetRange(from, to - from + 1);
    }

    public IReadOnlyList<ParagraphBlock> StoryOf(TextDocument document, string paragraphId) =>
        [.. tree.Paragraphs(stories.Find(document, paragraphId).Story)];

    public bool Contains(TextDocument document, string paragraphId) => IndexOf(document, paragraphId) >= 0;

    public int IndexOf(TextDocument document, string paragraphId)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Current(document).Indexes.TryGetValue(paragraphId, out var index)) return index;
        return Rebuilt(document).Indexes.GetValueOrDefault(paragraphId, -1);
    }

    public IReadOnlyDictionary<string, int> Indexes(TextDocument document) => Current(document).Indexes;

    private Snapshot Current(TextDocument document) =>
        _snapshots.TryGetValue(document, out var snapshot) && snapshot.Revision == document.Revision ? snapshot : Rebuilt(document);

    private Snapshot Rebuilt(TextDocument document)
    {
        var paragraphs = stories.Paragraphs(document).ToList();
        var indexes = new Dictionary<string, int>(paragraphs.Count, StringComparer.Ordinal);
        for (var index = 0; index < paragraphs.Count; index++) indexes.TryAdd(paragraphs[index].Id, index);
        var snapshot = new Snapshot(document.Revision, paragraphs, indexes);
        _snapshots.AddOrUpdate(document, snapshot);
        return snapshot;
    }

    private sealed record Snapshot(long Revision, List<ParagraphBlock> Paragraphs, Dictionary<string, int> Indexes);
}
