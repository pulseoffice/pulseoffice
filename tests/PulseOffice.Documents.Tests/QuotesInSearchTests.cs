using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class QuotesInSearchTests
{
    [Theory]
    [InlineData("l'amico", "l’amico", 1)]
    [InlineData("\"sì\"", "«sì»", 1)]
    [InlineData("l’amico", "l'amico", 0)]
    public void Straight_quotes_find_typographic_ones(string wanted, string text, int hits) =>
        Assert.Equal(hits, new TextPatternMatcher().Find(new TextPattern(wanted, MatchCase: false), text).Count);
}
