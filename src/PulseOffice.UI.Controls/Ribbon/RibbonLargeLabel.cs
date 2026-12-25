using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class RibbonLargeLabel : TextBlock
{
    public const double UsualWidth = 92;

    private readonly bool _uniform;
    private readonly double _usual;

    public RibbonLargeLabel(string text, double fontSize, bool uniform = true, double usualWidth = UsualWidth)
    {
        _uniform = uniform;
        _usual = usualWidth;
        Text = text;
        FontSize = fontSize;
        TextWrapping = TextWrapping.Wrap;
        TextAlignment = TextAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;
    }

    public double RoomForLines { get; init; } = double.PositiveInfinity;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = Math.Ceiling(TwoLineWidth()) + 1;
        if (_uniform) width = Math.Max(width, _usual);
        return new Size(width, base.MeasureOverride(new Size(width, availableSize.Height)).Height);
    }

    private double TwoLineWidth()
    {
        var text = Text ?? string.Empty;
        var width = WidthOf(text);
        if (width <= _usual || 2 * LineOf(text) > RoomForLines) return width;

        for (var space = text.IndexOf(' '); space >= 0; space = text.IndexOf(' ', space + 1))
            width = Math.Min(width, Math.Max(WidthOf(text[..space]), WidthOf(text[(space + 1)..])));

        return width;
    }

    private double LineOf(string text)
    {
        using var layout = new TextLayout(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, null);
        return layout.Height;
    }

    private double WidthOf(string text)
    {
        using var layout = new TextLayout(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, null);
        return layout.Width;
    }
}
