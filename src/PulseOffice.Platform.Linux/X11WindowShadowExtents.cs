using System.Runtime.InteropServices;
using PulseOffice.Platform;

namespace PulseOffice.Platform.Linux;

public sealed class X11WindowShadowExtents : IWindowShadowExtents
{
    private const string Library = "libX11.so.6";
    private const string FrameExtents = "_GTK_FRAME_EXTENTS";
    private const nint Cardinal = 6;
    private const int Replace = 0;
    private const int ItemBits = 32;

    public void Publish(nint window, ShadowExtents extents)
    {
        if (window == 0) return;
        try
        {
            var display = XOpenDisplay(null);
            if (display == 0) return;
            try
            {
                nint[] values = [extents.Left, extents.Right, extents.Top, extents.Bottom];
                _ = XChangeProperty(display, window, XInternAtom(display, FrameExtents, 0), Cardinal, ItemBits, Replace, values, values.Length);
            }
            finally
            {
                _ = XCloseDisplay(display);
            }
        }
        catch (Exception missing) when (missing is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }

    [DllImport(Library, CharSet = CharSet.Ansi)]
    private static extern nint XOpenDisplay(string? name);

    [DllImport(Library)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(Library, CharSet = CharSet.Ansi)]
    private static extern nint XInternAtom(nint display, string name, int onlyIfExists);

    [DllImport(Library)]
    private static extern int XChangeProperty(nint display, nint window, nint property, nint type, int format, int mode, nint[] data, int count);
}
