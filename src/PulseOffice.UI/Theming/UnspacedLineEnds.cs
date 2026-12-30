using System.Runtime.CompilerServices;
using System.Text;
using Avalonia.Media.TextFormatting;
using PulseOffice.Foundation.Text;

namespace PulseOffice.UI.Theming;

internal sealed class UnspacedLineEnds(ISyllableClusters clusters, IUnspacedWords words)
{
    private const int Following = 8;

    private readonly ConditionalWeakTable<TextLineBreak, object> _moved = [];

    public bool WasMoved(TextLineBreak? lineBreak) => lineBreak is not null && _moved.TryGetValue(lineBreak, out _);

    public TextLine? Settle(TextFormatter formatter, ITextSource source, TextLine line, int first, double width, TextParagraphProperties properties)
    {
        if (width <= 0 || line.NewLineLength > 0 || line.TrailingWhitespaceLength > 0 || line.Length < 2) return null;
        var text = Written(source, first, line.Length + Following);
        var cut = line.Length;
        if (cut >= text.Length) return null;
        var end = clusters.ScriptOf(text[cut]) != UnspacedScript.None && clusters.ScriptOf(text[cut - 1]) != UnspacedScript.None
            ? Preferred(text, cut)
            : BeforeLatinWord(text, cut);
        if (end <= 0 || end >= cut) return null;

        var settled = formatter.FormatLine(new BlockedAt(source, first + end, width), first, width, properties, null, null);
        if (settled is null || settled.Length != end)
        {
            settled?.Dispose();
            return null;
        }
        if (settled.TextLineBreak is { } lineBreak) _moved.AddOrUpdate(lineBreak, lineBreak);
        return settled;
    }

    private int Preferred(string text, int cut)
    {
        for (var end = cut; end > 0; end--)
            if (words.StartsAt(text, end)) return end;
        return clusters.WholeEnd(text, 0, cut);
    }

    private static int BeforeLatinWord(string text, int cut)
    {
        if (!LatinWord(text[cut]) || !LatinWord(text[cut - 1])) return 0;
        var start = cut - 1;
        while (start > 0 && LatinWord(text[start - 1])) start--;
        return start > 0 && EndsIdeographs(text[start - 1]) ? start : 0;
    }

    private static bool LatinWord(char character) => character < 0x250 && char.IsLetterOrDigit(character);

    private static bool EndsIdeographs(char character) =>
        character is (>= '\u2E80' and <= '\u9FFF') or (>= '\uF900' and <= '\uFAFF') or (>= '\uFF00' and <= '\uFFEF')
        && char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.OpenPunctuation;

    private static string Written(ITextSource source, int first, int length)
    {
        var text = new StringBuilder(length);
        while (text.Length < length && source.GetTextRun(first + text.Length) is TextCharacters { Length: > 0 } run) text.Append(run.Text.Span);
        return text.ToString();
    }

    private sealed class BlockedAt(ITextSource source, int position, double width) : ITextSource
    {
        private const string WideLetter = "W";
        private const double Overflowing = 2;

        public TextRun? GetTextRun(int textSourceIndex)
        {
            if (source.GetTextRun(textSourceIndex) is not { } run) return null;
            if (run is not TextCharacters { Properties: { } properties } || textSourceIndex > position || textSourceIndex + run.Length <= position) return run;
            return textSourceIndex < position
                ? new TextCharacters(run.Text[..(position - textSourceIndex)], properties)
                : new TextCharacters(WideLetter.AsMemory(), new GenericTextRunProperties(properties.Typeface, width * Overflowing, cultureInfo: properties.CultureInfo));
        }
    }
}
