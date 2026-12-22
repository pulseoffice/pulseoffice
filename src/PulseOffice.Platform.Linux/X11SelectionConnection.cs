using System.Runtime.InteropServices;
using System.Text;

namespace PulseOffice.Platform.Linux;

public interface IX11SelectionConnection
{
    bool Open();

    void Close();

    nint Window { get; }

    nint Atom(string name);

    void SetOwner(nint selection);

    nint Owner(nint selection);

    void Convert(nint selection, nint target, nint property);

    bool Pending();

    void Next(nint[] buffer);

    void Send(nint requestor, nint[] buffer);

    void Flush();

    void WriteAtoms(nint requestor, nint property, nint[] values);

    void WriteBytes(nint requestor, nint property, nint type, byte[] bytes);

    string? ReadProperty(nint property, nint stringType);
}

public interface IX11SelectionConnectionFactory
{
    IX11SelectionConnection Create();
}

public sealed class X11SelectionConnectionFactory : IX11SelectionConnectionFactory
{
    public IX11SelectionConnection Create() => new X11SelectionConnection();
}

public sealed class X11SelectionConnection : IX11SelectionConnection
{
    private const string Library = "libX11.so.6";
    private const nint AtomType = 4;
    private const int ReplaceMode = 0;

    private nint _display;

    public nint Window { get; private set; }

    public bool Open()
    {
        _display = XOpenDisplay(null);
        if (_display == 0) return false;
        Window = XCreateSimpleWindow(_display, XDefaultRootWindow(_display), 0, 0, 1, 1, 0, 0, 0);
        return true;
    }

    public void Close() => _ = XCloseDisplay(_display);

    public nint Atom(string name) => XInternAtom(_display, name, 0);

    public void SetOwner(nint selection) => _ = XSetSelectionOwner(_display, selection, Window, 0);

    public nint Owner(nint selection) => XGetSelectionOwner(_display, selection);

    public void Convert(nint selection, nint target, nint property) => _ = XConvertSelection(_display, selection, target, property, Window, 0);

    public bool Pending() => XPending(_display) > 0;

    public void Next(nint[] buffer) => _ = XNextEvent(_display, buffer);

    public void Send(nint requestor, nint[] buffer)
    {
        buffer[3] = _display;
        _ = XSendEvent(_display, requestor, 0, 0, buffer);
    }

    public void Flush() => _ = XFlush(_display);

    public void WriteAtoms(nint requestor, nint property, nint[] values) =>
        _ = XChangeAtoms(_display, requestor, property, AtomType, 32, ReplaceMode, values, values.Length);

    public void WriteBytes(nint requestor, nint property, nint type, byte[] bytes) =>
        _ = XChangeBytes(_display, requestor, property, type, 8, ReplaceMode, bytes, bytes.Length);

    public string? ReadProperty(nint property, nint stringType)
    {
        if (XGetWindowProperty(_display, Window, property, 0, int.MaxValue / 4, 1, 0, out var type, out _, out var items, out _, out var data) != 0 || data == 0) return null;
        try
        {
            var bytes = new byte[(int)items];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            return type == stringType ? Encoding.Latin1.GetString(bytes) : Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            _ = XFree(data);
        }
    }
    [DllImport(Library, CharSet = CharSet.Ansi)]
    private static extern nint XOpenDisplay(string? name);

    [DllImport(Library)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(Library)]
    private static extern nint XDefaultRootWindow(nint display);

    [DllImport(Library)]
    private static extern nint XCreateSimpleWindow(nint display, nint parent, int x, int y, uint width, uint height, uint border, nuint borderPixel, nuint background);

    [DllImport(Library, CharSet = CharSet.Ansi)]
    private static extern nint XInternAtom(nint display, string name, int onlyIfExists);

    [DllImport(Library)]
    private static extern int XSetSelectionOwner(nint display, nint selection, nint owner, nint time);

    [DllImport(Library)]
    private static extern nint XGetSelectionOwner(nint display, nint selection);

    [DllImport(Library)]
    private static extern int XConvertSelection(nint display, nint selection, nint target, nint property, nint requestor, nint time);

    [DllImport(Library)]
    private static extern int XPending(nint display);

    [DllImport(Library)]
    private static extern int XNextEvent(nint display, [Out] nint[] buffer);

    [DllImport(Library)]
    private static extern int XSendEvent(nint display, nint window, int propagate, nint mask, nint[] buffer);

    [DllImport(Library)]
    private static extern int XFlush(nint display);

    [DllImport(Library, EntryPoint = "XChangeProperty")]
    private static extern int XChangeAtoms(nint display, nint window, nint property, nint type, int format, int mode, nint[] data, int count);

    [DllImport(Library, EntryPoint = "XChangeProperty")]
    private static extern int XChangeBytes(nint display, nint window, nint property, nint type, int format, int mode, byte[] data, int count);

    [DllImport(Library)]
    private static extern int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, int delete, nint type,
        out nint actualType, out int actualFormat, out nuint items, out nuint after, out nint data);

    [DllImport(Library)]
    private static extern int XFree(nint data);
}
