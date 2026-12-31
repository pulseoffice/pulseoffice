using System.Runtime.CompilerServices;
using PulseOffice.Documents.Annotations;

namespace PulseOffice.Documents.Layout.Flow;

public interface INotePageRecord
{
    IReadOnlyDictionary<string, int>? Known(TextDocument document);

    void Remember(TextDocument document, IReadOnlyDictionary<string, int> slots);
}

public sealed class NotePageRecord : INotePageRecord
{
    private sealed record Entry(long Revision, IReadOnlyDictionary<string, int> Slots);

    private readonly ConditionalWeakTable<TextDocument, Entry> _entries = [];

    public IReadOnlyDictionary<string, int>? Known(TextDocument document) =>
        _entries.TryGetValue(document, out var entry) && entry.Revision == document.Revision ? entry.Slots : null;

    public void Remember(TextDocument document, IReadOnlyDictionary<string, int> slots) =>
        _entries.AddOrUpdate(document, new Entry(document.Revision, slots));
}

public sealed class LaidOutNotePages(INotePageRecord record, IPagedLayoutEngines engines) : INotePages
{
    public IReadOnlyDictionary<string, int> SlotsOnPage(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (record.Known(document) is { } known) return known;
        engines.Create().Layout(document);
        return record.Known(document) ?? new Dictionary<string, int>(StringComparer.Ordinal);
    }
}
