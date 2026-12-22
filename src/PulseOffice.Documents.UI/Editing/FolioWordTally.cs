using System.Runtime.CompilerServices;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Controls;
using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioWordTally
{
    int Words(TextDocument document, IReadOnlyList<ParagraphBlock> story);
}

public sealed class FolioWordTally(ICountedText counted, IDocumentStatisticsCounter statistics) : IFolioWordTally
{
    private sealed record Tally(long Revision, string StoryStart, int Words);

    private sealed class Counts
    {
        public Dictionary<string, (string Text, int Words)> Paragraphs { get; set; } = new(StringComparer.Ordinal);
    }

    private readonly ConditionalWeakTable<TextDocument, Tally> _tallies = new();
    private readonly ConditionalWeakTable<TextDocument, Counts> _counts = new();

    public int Words(TextDocument document, IReadOnlyList<ParagraphBlock> story)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(story);
        var start = story.Count > 0 ? story[0].Id : string.Empty;
        var revision = document.Revision;
        if (_tallies.TryGetValue(document, out var known) && known.Revision == revision && known.StoryStart == start) return known.Words;
        var previous = _counts.GetValue(document, _ => new Counts()).Paragraphs;
        var current = new Dictionary<string, (string Text, int Words)>(story.Count, StringComparer.Ordinal);
        var words = 0;
        var index = 0;
        foreach (var text in counted.Of(document, story))
        {
            var id = story[index++].Id;
            var count = previous.TryGetValue(id, out var seen) && string.Equals(seen.Text, text, StringComparison.Ordinal)
                ? seen.Words
                : statistics.Count([text]).Words;
            current[id] = (text, count);
            words += count;
        }
        _counts.GetValue(document, _ => new Counts()).Paragraphs = current;
        _tallies.AddOrUpdate(document, new Tally(revision, start, words));
        return words;
    }
}
