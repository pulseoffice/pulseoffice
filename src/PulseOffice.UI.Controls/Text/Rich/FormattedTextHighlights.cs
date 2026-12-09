using Avalonia;
using Avalonia.Media;

namespace PulseOffice.UI.Controls.Text.Rich;

public static class FormattedTextHighlights
{
    public static Geometry? SafeHighlight(this FormattedText text, Point origin, int start, int length)
    {
        if (start < 0 || length <= 0) return null;
        try
        {
            return text.BuildHighlightGeometry(origin, start, length);
        }
        catch (Exception failure) when (failure is InvalidOperationException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
