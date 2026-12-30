using PulseOffice.Documents.Layout.Inline;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class RunCapitalsTests
{
    private readonly TextCaseMapping _cases = new();

    [Fact]
    public void Georgian_letters_have_no_small_capitals_nor_word_capitals()
    {
        Assert.Null(_cases.SmallCapital('ა', "ka-GE"));
        Assert.Equal("აბ აბ", _cases.Map("აბ აბ", TextCase.Capitalize, "ka-GE"));
    }

    [Fact]
    public void Small_capitals_follow_the_language() => Assert.Equal(('İ', 'I'), (_cases.SmallCapital('i', "tr-TR"), _cases.SmallCapital('i', "en-US")));
}
