using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Presentations.UI;

public sealed class DeckTableTextExtent : ITableTextExtent
{
    private const double LineFactor = 1.2;

    private readonly EstimatedTableTextExtent _fallback = new();

    public double Width(string text, double size, bool bold)
    {
        if (text.Length == 0 || size <= 0) return 0;
        try
        {
            var typeface = new Typeface(ShapeTextStyle.Default.Family, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
            return new FormattedText(text, CultureInfo.CurrentCulture, ReadingDirection.Of(text), typeface, size, null).WidthIncludingTrailingWhitespace;
        }
        catch (InvalidOperationException)
        {
            return _fallback.Width(text, size, bold);
        }
    }

    public double LineHeight(double size) => size * LineFactor;
}
