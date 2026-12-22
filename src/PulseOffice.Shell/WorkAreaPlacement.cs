using Avalonia;

namespace PulseOffice.Shell;

public sealed record WorkAreaFit(PixelPoint Position, Size Size);

public static class WorkAreaPlacement
{
    private const double FrameAllowance = 48;

    private static readonly Vector GrabOffset = new(96, 18);

    public static PixelPoint UnderPointer(PixelPoint pointer, double scaling)
    {
        var scale = scaling > 0 ? scaling : 1;
        return new PixelPoint(pointer.X - (int)(GrabOffset.X * scale), pointer.Y - (int)(GrabOffset.Y * scale));
    }

    public static WorkAreaFit Fit(PixelRect workArea, double scaling, Size wanted, PixelPoint? at)
    {
        var scale = scaling > 0 ? scaling : 1;
        var roomWidth = workArea.Width / scale - FrameAllowance;
        var roomHeight = workArea.Height / scale - FrameAllowance;
        var width = double.IsFinite(wanted.Width) && wanted.Width > 0 ? Math.Min(wanted.Width, roomWidth) : roomWidth * 0.8;
        var height = double.IsFinite(wanted.Height) && wanted.Height > 0 ? Math.Min(wanted.Height, roomHeight) : roomHeight * 0.8;
        var pixelWidth = (int)Math.Ceiling((width + FrameAllowance / 2) * scale);
        var pixelHeight = (int)Math.Ceiling((height + FrameAllowance) * scale);
        var start = at ?? new PixelPoint(workArea.X + (workArea.Width - pixelWidth) / 2, workArea.Y + (workArea.Height - pixelHeight) / 2);
        var position = new PixelPoint(
            Math.Clamp(start.X, workArea.X, Math.Max(workArea.X, workArea.Right - pixelWidth)),
            Math.Clamp(start.Y, workArea.Y, Math.Max(workArea.Y, workArea.Bottom - pixelHeight)));
        return new WorkAreaFit(position, new Size(width, height));
    }
}
