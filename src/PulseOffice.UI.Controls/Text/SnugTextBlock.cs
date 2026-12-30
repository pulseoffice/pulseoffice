using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Text;

public class SnugTextBlock : TextBlock
{
    private const double TallestLine = 1.4;

    public SnugTextBlock() => ClipToBounds = false;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override Size MeasureOverride(Size availableSize)
    {
        HoldLines();
        return base.MeasureOverride(availableSize);
    }

    protected void HoldLines()
    {
        if (string.IsNullOrEmpty(Text)) return;
        using var layout = new TextLayout(Text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, null);
        var tallest = Math.Round(FontSize * TallestLine);
        var height = layout.Height / layout.TextLines.Count > tallest ? tallest : double.NaN;
        if (!LineHeight.Equals(height)) SetCurrentValue(LineHeightProperty, height);
    }
}
