using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class SpellingIgnoresTests
{
    private const string Text = "teh cat and teh dog";

    private static readonly WordSpan First = new(0, 3, "teh");
    private static readonly WordSpan Second = new(12, 3, "teh");

    [Fact]
    public void Ignore_once_ignores_only_that_occurrence_in_its_scope()
    {
        var ignores = new SpellingIgnores();

        ignores.IgnoreOnce("p1", Text, Second);

        Assert.True(ignores.Ignores(Text, Second, "p1"));
        Assert.False(ignores.Ignores(Text, First, "p1"));
        Assert.False(ignores.Ignores(Text, Second, "p2"));
        Assert.Equal([First], ignores.Kept(Text, [First, Second], "p1"));
    }

    [Fact]
    public void Ignore_once_follows_the_occurrence_when_text_moves_before_it()
    {
        var ignores = new SpellingIgnores();
        ignores.IgnoreOnce("p1", Text, Second);

        const string Edited = "so teh cat and teh dog";

        Assert.True(ignores.Ignores(Edited, new WordSpan(15, 3, "teh"), "p1"));
        Assert.False(ignores.Ignores(Edited, new WordSpan(3, 3, "teh"), "p1"));
    }

    [Fact]
    public void Ignore_all_covers_every_scope()
    {
        var ignores = new SpellingIgnores();

        ignores.IgnoreEverywhere("teh");

        Assert.Empty(ignores.Kept(Text, [First, Second], null));
    }
}
