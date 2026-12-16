using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PulseOffice.UI.Controls.Text;

public sealed class HyphenatingTextBlock : TextBlock
{
    private const char SoftHyphen = '­';

    private string _source = string.Empty;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public string Source
    {
        get => _source;
        set
        {
            _source = value ?? string.Empty;
            Text = _source.Replace(SoftHyphen.ToString(), string.Empty, StringComparison.Ordinal);
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var shown = Broken(availableSize.Width - Padding.Left - Padding.Right);
        if (!string.Equals(Text, shown, StringComparison.Ordinal)) Text = shown;
        return base.MeasureOverride(availableSize);
    }

    private string Broken(double width)
    {
        if (!_source.Contains(SoftHyphen) || double.IsInfinity(width) || width <= 0)
            return _source.Replace(SoftHyphen.ToString(), string.Empty, StringComparison.Ordinal);
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var hyphen = new TextLayout("-", typeface, FontSize, Foreground).Width;
        var layout = new TextLayout(_source, typeface, FontSize, Foreground, textWrapping: TextWrapping.Wrap, maxWidth: Math.Max(1, width - hyphen));
        var lines = new List<string>();
        foreach (var line in layout.TextLines)
        {
            var start = Math.Clamp(line.FirstTextSourceIndex, 0, _source.Length);
            var piece = _source.Substring(start, Math.Clamp(line.Length, 0, _source.Length - start));
            var hyphenated = piece.TrimEnd().EndsWith(SoftHyphen);
            piece = piece.Replace(SoftHyphen.ToString(), string.Empty, StringComparison.Ordinal);
            lines.Add(hyphenated ? piece.TrimEnd() + "-" : piece.TrimEnd());
        }
        return string.Join('\n', lines);
    }
}
