using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class RibbonLargeLabel : PulseOffice.UI.Controls.Text.SnugTextBlock
{
    public const double UsualWidth = 92;

    private readonly bool _uniform;
    private readonly double _usual;
    private int? _break;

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

    protected override Size MeasureOverride(Size availableSize)
    {
        HoldLines();
        var width = Math.Ceiling(ChooseLines()) + 1;
        if (_uniform) width = Math.Max(width, _usual);
        return new Size(width, base.MeasureOverride(new Size(width, availableSize.Height)).Height);
    }

    protected override TextLayout CreateTextLayout(string? text) =>
        base.CreateTextLayout(_break is { } space && text is not null && space < text.Length ? $"{text[..space]}\n{text[(space + 1)..]}" : text);

    private double ChooseLines()
    {
        var text = Text ?? string.Empty;
        var width = WidthOf(text);
        _break = null;
        if (width <= _usual || 2 * LineOf(text) > RoomForLines) return width;

        for (var space = text.IndexOf(' '); space >= 0; space = text.IndexOf(' ', space + 1))
        {
            if (!HoldsWord(text[..space]) || !HoldsWord(text[(space + 1)..])) continue;
            var broken = Math.Max(WidthOf(text[..space]), WidthOf(text[(space + 1)..]));
            if (broken >= width) continue;
            width = broken;
            _break = space;
        }

        return width;
    }

    private bool HoldsWord(string line) => line.Any(char.IsLetterOrDigit);

    private double LineOf(string text)
    {
        using var layout = new TextLayout(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, null);
        return double.IsNaN(LineHeight) ? layout.Height : LineHeight;
    }

    private double WidthOf(string text)
    {
        using var layout = new TextLayout(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, null);
        return layout.Width;
    }
}
