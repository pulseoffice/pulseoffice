using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Formatting;

public sealed record ObjectPlace(Control Host, Rect Bounds);

public interface IPlacedOnScreenFormatTarget : IFormatTarget
{
    ObjectPlace? Place { get; }
}

public sealed record PictureCrop(double Left, double Top, double Right, double Bottom)
{
    public const double Maximum = 0.49;

    public PictureCrop((double Left, double Top, double Right, double Bottom) crop)
        : this(crop.Left, crop.Top, crop.Right, crop.Bottom)
    {
    }

    public (double Left, double Top, double Right, double Bottom) Values => (Left, Top, Right, Bottom);

    public Rect Full(Rect visible)
    {
        var width = visible.Width / Math.Max(0.02, 1 - Left - Right);
        var height = visible.Height / Math.Max(0.02, 1 - Top - Bottom);
        return new Rect(visible.X - Left * width, visible.Y - Top * height, width, height);
    }

    public PictureCrop Keeping(Rect full, Rect kept) =>
        full.Width <= 0 || full.Height <= 0
            ? this
            : new PictureCrop(
                Clamp((kept.X - full.X) / full.Width),
                Clamp((kept.Y - full.Y) / full.Height),
                Clamp((full.Right - kept.Right) / full.Width),
                Clamp((full.Bottom - kept.Bottom) / full.Height));

    private static double Clamp(double fraction) => double.IsFinite(fraction) ? Math.Round(Math.Clamp(fraction, 0, Maximum), 4) : 0;
}

public static class PictureCropFrame
{
    public static ObjectFrame Keeping(ObjectFrame frame, Rect visible, Rect kept)
    {
        if (visible.Width <= 0 || visible.Height <= 0) return frame;
        var scaleX = frame.Width / visible.Width;
        var scaleY = frame.Height / visible.Height;
        var shift = kept.Center - visible.Center;
        var angle = (frame.Rotation ?? 0) * Math.PI / 180;
        var turnedX = shift.X * Math.Cos(angle) - shift.Y * Math.Sin(angle);
        var turnedY = shift.X * Math.Sin(angle) + shift.Y * Math.Cos(angle);
        var width = kept.Width * scaleX;
        var height = kept.Height * scaleY;
        var centerX = frame.X + frame.Width / 2 + turnedX * scaleX;
        var centerY = frame.Y + frame.Height / 2 + turnedY * scaleY;
        return frame with { X = centerX - width / 2, Y = centerY - height / 2, Width = width, Height = height };
    }
}
