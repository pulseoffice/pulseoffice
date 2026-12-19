using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.Platform.Linux;

public sealed class X11SelectionClipboard(IEnvironmentVariables environment, ILogger<X11SelectionClipboard> logger, string selection = "PRIMARY")
    : ISelectionClipboard, IClipboardOwner, IDisposable
{
    private const string Library = "libX11.so.6";
    private const int SelectionClear = 29;
    private const int SelectionRequest = 30;
    private const int SelectionNotify = 31;
    private const nint AtomType = 4;
    private const nint StringType = 31;
    private const int ReplaceMode = 0;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMilliseconds(500);

    private readonly BlockingCollection<Action> _work = [];
    private readonly Lock _gate = new();
    private Thread? _thread;
    private nint _display;
    private nint _window;
    private nint _primary;
    private nint _targets;
    private nint _utf8;
    private nint _text;
    private nint _property;
    private string? _owned;
    private readonly Dictionary<nint, byte[]> _extraByAtom = [];
    private nint _plain;
    private nint _plainUtf8;
    private volatile bool _owning;
    private TaskCompletionSource<string?>? _pending;
    private bool _failed;

    public bool IsAvailable => !_failed && !string.IsNullOrEmpty(environment.Get("DISPLAY"));

    public bool Owns => _owning;

    public void Offer(string text) => Own(text, new Dictionary<string, byte[]>());

    public void Own(string text, IReadOnlyDictionary<string, byte[]> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        if (!IsAvailable || string.IsNullOrEmpty(text) || !Start()) return;
        _owning = true;
        _work.Add(() =>
        {
            _owned = text;
            _extraByAtom.Clear();
            foreach (var (name, bytes) in targets) _extraByAtom[XInternAtom(_display, name, 0)] = bytes;
            _ = XSetSelectionOwner(_display, _primary, _window, 0);
            _ = XFlush(_display);
        });
    }

    public async Task<string?> ReadAsync(CancellationToken ct = default)
    {
        if (!IsAvailable || !Start()) return null;
        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Add(() =>
        {
            if (XGetSelectionOwner(_display, _primary) == _window)
            {
                answer.TrySetResult(_owned);
                return;
            }
            _pending?.TrySetResult(null);
            _pending = answer;
            _ = XConvertSelection(_display, _primary, _utf8, _property, _window, 0);
            _ = XFlush(_display);
        });
        try
        {
            return await answer.Task.WaitAsync(ReadTimeout, ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    public void Dispose() => _work.CompleteAdding();

    private bool Start()
    {
        lock (_gate)
        {
            if (_thread is not null) return !_failed;
            try
            {
                _display = XOpenDisplay(null);
                if (_display == 0)
                {
                    _failed = true;
                    return false;
                }
                _window = XCreateSimpleWindow(_display, XDefaultRootWindow(_display), 0, 0, 1, 1, 0, 0, 0);
                _primary = XInternAtom(_display, selection, 0);
                _plain = XInternAtom(_display, "text/plain", 0);
                _plainUtf8 = XInternAtom(_display, "text/plain;charset=utf-8", 0);
                _targets = XInternAtom(_display, "TARGETS", 0);
                _utf8 = XInternAtom(_display, "UTF8_STRING", 0);
                _text = XInternAtom(_display, "TEXT", 0);
                _property = XInternAtom(_display, "PULSEOFFICE_SELECTION", 0);
            }
            catch (Exception missing) when (missing is DllNotFoundException or EntryPointNotFoundException)
            {
                logger.LogInformation(missing, "The X11 selection clipboard is not available");
                _failed = true;
                return false;
            }
            _thread = new Thread(Loop) { IsBackground = true, Name = "X11 selection clipboard" };
            _thread.Start();
            return true;
        }
    }

    private void Loop()
    {
        var buffer = new nint[24];
        while (!_work.IsCompleted)
        {
            while (_work.TryTake(out var job)) job();
            while (XPending(_display) > 0)
            {
                _ = XNextEvent(_display, buffer);
                Handle(buffer);
            }
            if (_work.TryTake(out var next, 15)) next();
        }
        _ = XCloseDisplay(_display);
    }

    private void Handle(nint[] buffer)
    {
        switch ((int)buffer[0])
        {
            case SelectionClear:
                _owned = null;
                _owning = false;
                break;
            case SelectionRequest:
                Answer(buffer);
                break;
            case SelectionNotify:
                _pending?.TrySetResult(buffer[7] == 0 ? null : ReadProperty());
                _pending = null;
                break;
        }
    }

    private void Answer(nint[] request)
    {
        var requestor = request[5];
        var target = request[7];
        var property = request[8] == 0 ? target : request[8];
        var granted = _owned is { } text && Write(requestor, target, property, text);
        nint[] notify = new nint[24];
        notify[0] = SelectionNotify;
        notify[2] = 1;
        notify[3] = _display;
        notify[4] = requestor;
        notify[5] = request[6];
        notify[6] = target;
        notify[7] = granted ? property : 0;
        notify[8] = request[9];
        _ = XSendEvent(_display, requestor, 0, 0, notify);
        _ = XFlush(_display);
    }

    private bool Write(nint requestor, nint target, nint property, string text)
    {
        if (target == _targets)
        {
            nint[] offered = [_targets, _utf8, _text, StringType, _plainUtf8, _plain, .. _extraByAtom.Keys];
            _ = XChangeProperty(requestor, property, AtomType, 32, offered, offered.Length);
            return true;
        }
        if (target == _utf8 || target == _text || target == _plainUtf8)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            _ = XChangeBytes(_display, requestor, property, target == _plainUtf8 ? _plainUtf8 : _utf8, 8, ReplaceMode, bytes, bytes.Length);
            return true;
        }
        if (_extraByAtom.TryGetValue(target, out var extra))
        {
            _ = XChangeBytes(_display, requestor, property, target, 8, ReplaceMode, extra, extra.Length);
            return true;
        }
        if (target == StringType || target == _plain)
        {
            var bytes = Latin1(text);
            _ = XChangeBytes(_display, requestor, property, target, 8, ReplaceMode, bytes, bytes.Length);
            return true;
        }
        return false;
    }

    private static byte[] Latin1(string text) =>
        [.. text.EnumerateRunes().Select(rune => rune.Value <= 0xFF ? (byte)rune.Value : (byte)'?')];

    private int XChangeProperty(nint requestor, nint property, nint type, int format, nint[] values, int count) =>
        XChangeAtoms(_display, requestor, property, type, format, ReplaceMode, values, count);

    private string? ReadProperty()
    {
        if (XGetWindowProperty(_display, _window, _property, 0, int.MaxValue / 4, 1, 0, out var type, out _, out var items, out _, out var data) != 0 || data == 0) return null;
        try
        {
            var bytes = new byte[(int)items];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            return type == StringType ? Encoding.Latin1.GetString(bytes) : Encoding.UTF8.GetString(bytes);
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
