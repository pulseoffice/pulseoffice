using PulseOffice.Foundation.Text;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class UnspacedWordsTests
{
    private readonly SyllableClusters _clusters = new();
    private readonly UnspacedWords _words = new();

    [Theory]
    [InlineData("เอกสารภาษาไทย", "เอกสาร|ภาษา|ไทย")]
    [InlineData("ก็มีความสุข", "ก็|มี|ความ|สุข")]
    [InlineData("ພາສາລາວ", "ພາສາ|ລາວ")]
    [InlineData("ភាសាខ្មែរល្អ", "ភាសាខ្មែរ|ល្អ")]
    [InlineData("မြန်မာစာ", "မြန်မာ|စာ")]
    [InlineData("file name", "file name")]
    public void Lines_break_between_words(string text, string expected) =>
        Assert.Equal(expected, string.Concat(text.Select((letter, index) => _words.StartsAt(text, index) ? "|" + letter : letter.ToString())));

    [Theory]
    [InlineData("เป็น", "เป็น")]
    [InlineData("กะทำ", "กะ|ทำ")]
    [InlineData("กั้นสัตว์", "กั้น|สัตว์")]
    [InlineData("ខ្មែរ", "ខ្មែ|រ")]
    [InlineData("မြန်မာ", "မြန်|မာ")]
    [InlineData("เก่า", "เก่า")]
    public void Syllable_clusters_stay_whole(string text, string expected) =>
        Assert.Equal(expected, string.Concat(text.Select((letter, index) => index > 0 && !_clusters.Splits(text, index) ? "|" + letter : letter.ToString())));

    [Fact]
    public void A_forced_break_moves_to_the_edge_of_the_cluster()
    {
        Assert.Equal(2, _clusters.WholeEnd("กะเก่า", 0, 3));
        Assert.Equal(4, _clusters.WholeEnd("เก่ากะ", 0, 1));
        Assert.Equal(2, _clusters.WholeEnd("abc", 0, 2));
    }

    [Fact]
    public void Shapes_break_between_words()
    {
        const string text = "เอกสารภาษาไทย";

        Assert.Equal(new LineSplit(6, 6), new FirstLineBreaker().Break(text, 9, end => end));
    }
}
