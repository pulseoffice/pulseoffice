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

    private readonly ConditionalWeakTable<TextDocument, Tally> _tallies = new();

    public int Words(TextDocument document, IReadOnlyList<ParagraphBlock> story)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(story);
        var start = story.Count > 0 ? story[0].Id : string.Empty;
        var revision = document.Revision;
        if (_tallies.TryGetValue(document, out var known) && known.Revision == revision && known.StoryStart == start) return known.Words;
        var words = statistics.Count(counted.Of(document, story)).Words;
        _tallies.AddOrUpdate(document, new Tally(revision, start, words));
        return words;
    }
}
