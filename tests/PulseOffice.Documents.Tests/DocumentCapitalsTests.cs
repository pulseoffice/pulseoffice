using System.Globalization;
using PulseOffice.Documents.Fields;
using PulseOffice.Foundation.Text;
using PulseOffice.Text;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class DocumentCapitalsTests
{
    private readonly DocumentCapitals _capitals = new();

    [Theory]
    [InlineData("ka-GE", "თბილისი აქ", "თბილისი აქ")]
    [InlineData("hy-AM", "և արև", "Եվ Արև")]
    [InlineData("nl-NL", "ijs eten", "IJs Eten")]
    [InlineData("tr-TR", "iyi gün", "İyi Gün")]
    public void Titles_follow_the_language(string language, string text, string expected) =>
        Assert.Equal(expected, _capitals.Titles(text, CultureInfo.GetCultureInfo(language)));

    [Theory]
    [InlineData(TextCaseKind.Upper, "hy", "արև", "ԱՐԵՎ")]
    [InlineData(TextCaseKind.Upper, "ka", "აბ", "\u1C90\u1C91")]
    [InlineData(TextCaseKind.Lower, "ka", "\u1C90\u1C91", "აბ")]
    [InlineData(TextCaseKind.Sentence, "ka", "აბ. აბ", "აბ. აბ")]
    [InlineData(TextCaseKind.Sentence, "hy", "և այո", "Եվ այո")]
    [InlineData(TextCaseKind.Title, "ka", "აბ", "აბ")]
    [InlineData(TextCaseKind.Toggle, "ka", "აბ", "აბ")]
    public void Change_case_follows_the_language(TextCaseKind kind, string language, string text, string expected) =>
        Assert.Equal(expected, new TextCases()[kind].Apply(text, language));

    [Theory]
    [InlineData(MergeCases.FirstCap, "ka-GE", "აბ", "აბ")]
    [InlineData(MergeCases.Caps, "hy-AM", "և արև", "Եվ Արև")]
    [InlineData(MergeCases.Upper, "hy-AM", "արև", "ԱՐԵՎ")]
    public void Merge_fields_follow_the_language(string casing, string language, string text, string expected) =>
        Assert.Equal(expected, new MergeValueFormat(new WordNumberPictures()).Shown(text, new FieldDetail { Format = casing }, CultureInfo.GetCultureInfo(language)));
}
