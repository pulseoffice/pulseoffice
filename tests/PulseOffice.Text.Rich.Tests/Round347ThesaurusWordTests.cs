using Xunit;

namespace PulseOffice.Text.Rich.Tests;

public sealed class Round347ThesaurusWordTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(0)]
    [InlineData(2)]
    public void The_lookup_word_is_the_one_touching_the_caret(int caret) =>
        Assert.Equal((0, 4), new CaretWord().Enclosing("casa nuova", caret));

    [Fact]
    public void A_caret_between_spaces_touches_no_word() =>
        Assert.Equal((5, 5), new CaretWord().Enclosing("casa  nuova", 5));
}
