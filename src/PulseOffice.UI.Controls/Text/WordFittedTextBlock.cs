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

    private double LongestWord()
    {
        if (string.IsNullOrEmpty(Text)) return 0;
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        return Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word =>
            {
                using var layout = new TextLayout(word, typeface, FontSize, null);
                return layout.WidthIncludingTrailingWhitespace;
            })
            .DefaultIfEmpty(0)
            .Max();
    }
}
