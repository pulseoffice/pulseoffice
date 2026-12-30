using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Text;

public sealed class WordFittedTextBlock : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override Size MeasureOverride(Size availableSize)
    {
        var room = availableSize.Width - Padding.Left - Padding.Right;
        var wrapping = double.IsFinite(room) && LongestWord() > room ? TextWrapping.NoWrap : TextWrapping.Wrap;
        if (TextWrapping != wrapping) SetCurrentValue(TextWrappingProperty, wrapping);
        return base.MeasureOverride(availableSize);
    }

    protected override TextLayout CreateTextLayout(string? text)
    {
        var layout = base.CreateTextLayout(text);
        if (text is null || TextWrapping != TextWrapping.Wrap || !LineWords.KeepsKoreanWords(text)) return layout;
        var broken = text.ToCharArray();
        while (SpaceBeforeSplitWord(layout, broken) is { } space)
        {
            broken[space] = '\n';
            var (width, height) = (layout.MaxWidth, layout.MaxHeight);
            layout.Dispose();
            layout = Uncached(new string(broken), width, height);
        }

        return layout;
    }

    private TextLayout Uncached(string text, double width, double height) =>
        new(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, Foreground, TextAlignment, TextWrapping, TextTrimming,
            TextDecorations, FlowDirection, width, height, LineHeight, LetterSpacing, MaxLines, FontFeatures);

    private static int? SpaceBeforeSplitWord(TextLayout layout, char[] text)
    {
        foreach (var line in layout.TextLines)
        {
            var end = line.FirstTextSourceIndex + line.Length;
            if (end <= 0 || end >= text.Length || !LineWords.SplitsKoreanWord(text[end - 1], text[end])) continue;
            var space = Array.LastIndexOf(text, ' ', end - 1, line.Length);
            if (space > line.FirstTextSourceIndex) return space;
        }

        return null;
    }

    private double WidthOf(string text)
    {
        using var layout = new TextLayout(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, null);
        return layout.WidthIncludingTrailingWhitespace;
    }

    private double LongestWord()
    {
        if (string.IsNullOrEmpty(Text)) return 0;
        return LineWords.Of(Text).Select(WidthOf).DefaultIfEmpty(0).Max();
    }
}
