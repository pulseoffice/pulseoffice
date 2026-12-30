using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using PulseOffice.Testing;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LatinWordsBetweenIdeographsTests(HeadlessDesktopSession headless)
{
    private const string Text = "A1やA1:B3のような参照、ABOVE、LEFT、BELOW、RIGHTの語、SUM、AVERAGE、MIN、MAX、COUNT、PRODUCTの関数を使用できます。";

    [Fact]
    public Task A_line_never_ends_inside_a_latin_word_that_follows_ideographs() => headless.Session.Dispatch(() =>
    {
        var formatter = new DirectedTextFormatter(TextFormatter.Current);
        var run = new GenericTextRunProperties(Typeface.Default, 12);
        var paragraph = new GenericTextParagraphProperties(run, textWrapping: TextWrapping.Wrap);
        for (var width = 90.0; width < 400; width += 11)
        {
            var (start, next) = (0, (TextLineBreak?)null);
            while (start < Text.Length && formatter.FormatLine(new Source(run), start, width, paragraph, next) is { Length: > 0 } line)
            {
                start += line.Length;
                next = line.TextLineBreak;
                Assert.False(start < Text.Length && char.IsAsciiLetter(Text[start - 1]) && char.IsAsciiLetter(Text[start]), $"{Text[..Math.Min(start, Text.Length)]}| at {width}");
            }
            Assert.True(start >= Text.Length);
        }
    }, CancellationToken.None);

    private sealed class Source(TextRunProperties properties) : ITextSource
    {
        public TextRun? GetTextRun(int textSourceIndex) =>
            textSourceIndex < Text.Length ? new TextCharacters(Text.AsMemory(textSourceIndex), properties) : new TextEndOfParagraph();
    }
}
