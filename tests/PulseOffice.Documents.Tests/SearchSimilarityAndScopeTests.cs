using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class SearchSimilarityAndScopeTests
{
    private readonly DocumentSearch _search = new();

    [Fact]
    public void Similarity_search_finds_words_within_a_few_edits()
    {
        var paragraph = new ParagraphBlock("p1", "colour color colr banana");

        var found = _search.FindAll([paragraph], new SearchQuery("color") { Similar = true });

        Assert.Equal([DocumentRange.In("p1", 0, 6), DocumentRange.In("p1", 7, 12), DocumentRange.In("p1", 13, 17)], found);
    }

    [Fact]
    public void Selection_only_keeps_matches_inside_the_range_across_paragraphs()
    {
        ParagraphBlock[] paragraphs = [new("p1", "cat cat"), new("p2", "cat"), new("p3", "cat")];
        var within = new DocumentRange(new DocumentPosition("p1", 4), new DocumentPosition("p2", 3));

        var found = _search.FindAll(paragraphs, new SearchQuery("cat") { Within = within });

        Assert.Equal([DocumentRange.In("p1", 4, 7), DocumentRange.In("p2", 0, 3)], found);
    }
}
