using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Text;

public sealed class WordFittedTextBlock : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);

    private double _room = double.PositiveInfinity;

    protected override Size MeasureOverride(Size availableSize)
    {
        var room = availableSize.Width - Padding.Left - Padding.Right;
        var wrapping = double.IsFinite(room) && LongestWord() > room ? TextWrapping.NoWrap : TextWrapping.Wrap;
        _room = room - 1;
        if (TextWrapping != wrapping) SetCurrentValue(TextWrappingProperty, wrapping);
        return base.MeasureOverride(availableSize);
    }

    protected override TextLayout CreateTextLayout(string? text) =>
        base.CreateTextLayout(text is not null && TextWrapping == TextWrapping.Wrap && double.IsFinite(_room) && LineWords.KeepsKoreanWords(text) ? BrokenBetweenWords(text) : text);

    private string BrokenBetweenWords(string text)
    {
        var broken = text.ToCharArray();
        var start = 0;
        var chosen = -1;
        for (var end = text.IndexOf(' '); end >= 0; end = end + 1 < text.Length ? text.IndexOf(' ', end + 1) : -1)
        {
            if (chosen >= start && WidthOf(text[start..end]) > _room)
            {
                broken[chosen] = '\n';
                start = chosen + 1;
            }

            chosen = end;
        }

        if (chosen >= start && WidthOf(text[start..]) > _room) broken[chosen] = '\n';
        return new string(broken);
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
