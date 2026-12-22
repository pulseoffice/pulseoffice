using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class Round344WordScriptsTests
{
    private readonly WordScripts _scripts = new();
    private static readonly LanguageTag Italian = LanguageTag.Parse("it-IT");

    [Theory]
    [InlineData("ciao", true)]
    [InlineData("perché", true)]
    [InlineData("مرحبا", false)]
    [InlineData("שלום", false)]
    [InlineData("привет", false)]
    [InlineData("2025", true)]
    public void A_word_is_checked_only_in_the_script_of_the_dictionary(string word, bool covered) =>
        Assert.Equal(covered, _scripts.Covers(Italian, word));

    [Fact]
    public void Arabic_words_are_checked_by_an_Arabic_dictionary() =>
        Assert.True(_scripts.Covers(LanguageTag.Parse("ar"), "مرحبا"));
}
