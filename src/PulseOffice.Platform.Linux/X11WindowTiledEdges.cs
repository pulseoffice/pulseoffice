using System.Runtime.InteropServices;

namespace PulseOffice.Platform.Linux;

public sealed class GtkEdgeConstraints
{
    private const long TopTiled = 1 << 0;
    private const long RightTiled = 1 << 2;
    private const long BottomTiled = 1 << 4;
    private const long LeftTiled = 1 << 6;

    public TiledEdges Decode(long constraints)
    {
        var edges = TiledEdges.None;
        if ((constraints & TopTiled) != 0) edges |= TiledEdges.Top;
        if ((constraints & RightTiled) != 0) edges |= TiledEdges.Right;
        if ((constraints & BottomTiled) != 0) edges |= TiledEdges.Bottom;
        if ((constraints & LeftTiled) != 0) edges |= TiledEdges.Left;
        return edges;
    }
}

public sealed class X11WindowTiledEdges(GtkEdgeConstraints constraints) : IWindowTiledEdges
{
    private const string Library = "libX11.so.6";
    private const string EdgeConstraints = "_GTK_EDGE_CONSTRAINTS";
    private const nint Cardinal = 6;
    private const int Success = 0;

    public TiledEdges Read(nint window)
    {
        if (window == 0) return TiledEdges.None;
        try
        {
            var display = XOpenDisplay(null);
            if (display == 0) return TiledEdges.None;
            try
            {
                var atom = XInternAtom(display, EdgeConstraints, 1);
                if (atom == 0) return TiledEdges.None;
                if (XGetWindowProperty(display, window, atom, 0, 1, 0, Cardinal, out _, out var format, out var items, out _, out var data) != Success || data == 0)
                    return TiledEdges.None;
                try
                {
                    return format == 32 && items > 0 ? constraints.Decode(Marshal.ReadIntPtr(data)) : TiledEdges.None;
                }
                finally
                {
                    _ = XFree(data);
                }
            }
            finally
            {
                _ = XCloseDisplay(display);
            }
        }
        catch (Exception missing) when (missing is DllNotFoundException or EntryPointNotFoundException)
        {
            return TiledEdges.None;
        }
    }

    [DllImport(Library, CharSet = CharSet.Ansi)]
    private static extern nint XOpenDisplay(string? name);

    [DllImport(Library)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(Library, CharSet = CharSet.Ansi)]
    private static extern nint XInternAtom(nint display, string name, int onlyIfExists);

    [DllImport(Library)]
    private static extern int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, int delete, nint requestedType,
        out nint actualType, out int actualFormat, out nuint items, out nuint bytesAfter, out nint data);

    [DllImport(Library)]
    private static extern int XFree(nint data);
}
