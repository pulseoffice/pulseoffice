using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Text;

public class SnugTextBlock : TextBlock
{
    private const double TallestLine = 1.4;
    private const string Reference = "x";

    private double? _baseline;

    public SnugTextBlock() => ClipToBounds = false;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override Size MeasureOverride(Size availableSize)
    {
        HoldLines();
        return base.MeasureOverride(availableSize);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        var held = _baseline is { } baseline && TextLayout.TextLines is [{ } first, ..] ? baseline - first.Baseline : 0;
        base.RenderTextLayout(context, origin + new Point(0, held));
    }

    protected void HoldLines()
    {
        if (string.IsNullOrEmpty(Text)) return;
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        using var layout = new TextLayout(Text, typeface, FontSize, null);
        var tallest = Math.Round(FontSize * TallestLine);
        var height = layout.Height / layout.TextLines.Count > tallest ? tallest : double.NaN;
        _baseline = double.IsNaN(height) ? null : BaselineWithin(height, typeface, layout);
        if (!LineHeight.Equals(height)) SetCurrentValue(LineHeightProperty, height);
    }

    private double BaselineWithin(double height, Typeface typeface, TextLayout natural)
    {
        using var usual = new TextLayout(Reference, typeface, FontSize, null);
        var baseline = usual.TextLines[0].Baseline + (height - usual.Height) / 2;
        var below = natural.TextLines.Max(line => line.Height + line.OverhangAfter - line.Baseline);
        var above = natural.TextLines.Max(line => line.Baseline + line.Extent - line.Height - line.OverhangAfter);
        return above + below > height ? (height + above - below) / 2 : Math.Clamp(baseline, above, height - below);
    }
}
