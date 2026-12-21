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
            return text.FlowDirection == FlowDirection.RightToLeft
                ? Unmirrored(text, origin, start, length)
                : text.BuildHighlightGeometry(origin, start, length);
        }
        catch (Exception failure) when (failure is InvalidOperationException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static Geometry? Unmirrored(FormattedText text, Point origin, int start, int length)
    {
        var available = text.MaxTextWidth;
        if (!double.IsPositiveInfinity(available)) return Mirrored(text.BuildHighlightGeometry(origin, start, length), 2 * origin.X + available);

        var natural = text.WidthIncludingTrailingWhitespace;
        text.MaxTextWidth = Math.Ceiling(natural) + 1;
        try
        {
            return Mirrored(text.BuildHighlightGeometry(origin, start, length), 2 * origin.X + natural);
        }
        finally
        {
            text.MaxTextWidth = available;
        }
    }

    private static Geometry? Mirrored(Geometry? geometry, double axis)
    {
        if (geometry is not null) geometry.Transform = new MatrixTransform(new Matrix(-1, 0, 0, 1, axis, 0));
        return geometry;
    }
}
