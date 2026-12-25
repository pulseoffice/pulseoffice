using PulseOffice.Text;
using Xunit;

namespace PulseOffice.Text.Tests;

public sealed class TextCaseLanguageTests
{
    private readonly TextCases _cases = new();

    [Theory]
    [InlineData(TextCaseKind.Upper, "iyi ışık", "tr-TR", "İYİ IŞIK")]
    [InlineData(TextCaseKind.Lower, "IŞIK İYİ", "tr-TR", "ışık iyi")]
    [InlineData(TextCaseKind.Sentence, "iyi. ince", "tr-TR", "İyi. İnce")]
    [InlineData(TextCaseKind.Title, "iyi gün", "tr-TR", "İyi Gün")]
    [InlineData(TextCaseKind.Upper, "in", "en-US", "IN")]
    public void Case_follows_the_language_of_the_text(TextCaseKind kind, string text, string language, string expected) =>
        Assert.Equal(expected, _cases[kind].Apply(text, language));
}
