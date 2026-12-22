using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.Platform.Linux;

public sealed class X11SelectionClipboard(
    IEnvironmentVariables environment,
    ILogger<X11SelectionClipboard> logger,
    IX11SelectionConnectionFactory connections,
    string selection = "PRIMARY")
    : ISelectionClipboard, IClipboardOwner, IDisposable
{
    private const int SelectionClear = 29;
    private const int SelectionRequest = 30;
    private const int SelectionNotify = 31;
    private const nint StringType = 31;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMilliseconds(500);

    private readonly BlockingCollection<Action> _work = [];
    private readonly Lock _gate = new();
    private IX11SelectionConnection? _connection;
    private Thread? _thread;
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

    private IX11SelectionConnection X => _connection!;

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
            foreach (var (name, bytes) in targets) _extraByAtom[X.Atom(name)] = bytes;
            X.SetOwner(_primary);
            X.Flush();
        });
    }

    public async Task<string?> ReadAsync(CancellationToken ct = default)
    {
        if (!IsAvailable || !Start()) return null;
        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Add(() =>
        {
            if (X.Owner(_primary) == X.Window)
            {
                answer.TrySetResult(_owned);
                return;
            }
            _pending?.TrySetResult(null);
            _pending = answer;
            X.Convert(_primary, _utf8, _property);
            X.Flush();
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
                var connection = connections.Create();
                if (!connection.Open())
                {
                    _failed = true;
                    return false;
                }
                _connection = connection;
                _primary = X.Atom(selection);
                _plain = X.Atom("text/plain");
                _plainUtf8 = X.Atom("text/plain;charset=utf-8");
                _targets = X.Atom("TARGETS");
                _utf8 = X.Atom("UTF8_STRING");
                _text = X.Atom("TEXT");
                _property = X.Atom("PULSEOFFICE_SELECTION");
            }
            catch (Exception missing) when (missing is DllNotFoundException or EntryPointNotFoundException)
            {
                logger.LogInformation(missing, "The X11 selection clipboard is not available");
                _failed = true;
                return false;
            }
            _thread = new Thread(Loop) { IsBackground = true, Name = $"X11 {selection} selection" };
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
            while (X.Pending())
            {
                X.Next(buffer);
                Handle(buffer);
            }
            if (_work.TryTake(out var next, 15)) next();
        }
        X.Close();
    }

    private void Handle(nint[] buffer)
    {
        switch ((int)buffer[0])
        {
            case SelectionClear when buffer[5] == _primary:
                Lose();
                break;
            case SelectionRequest:
                Answer(buffer);
                break;
            case SelectionNotify:
                _pending?.TrySetResult(buffer[7] == 0 ? null : X.ReadProperty(_property, StringType));
                _pending = null;
                break;
        }
    }

    private void Lose()
    {
        if (X.Owner(_primary) == X.Window)
        {
            logger.LogDebug("Ignored a stale clear of the {Selection} selection, which this connection owns again", selection);
            return;
        }
        _owned = null;
        _owning = false;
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
        notify[4] = requestor;
        notify[5] = request[6];
        notify[6] = target;
        notify[7] = granted ? property : 0;
        notify[8] = request[9];
        X.Send(requestor, notify);
        X.Flush();
    }

    private bool Write(nint requestor, nint target, nint property, string text)
    {
        if (target == _targets)
        {
            X.WriteAtoms(requestor, property, [_targets, _utf8, _text, StringType, _plainUtf8, _plain, .. _extraByAtom.Keys]);
            return true;
        }
        if (target == _utf8 || target == _text || target == _plainUtf8)
        {
            X.WriteBytes(requestor, property, target == _plainUtf8 ? _plainUtf8 : _utf8, Encoding.UTF8.GetBytes(text));
            return true;
        }
        if (_extraByAtom.TryGetValue(target, out var extra))
        {
            X.WriteBytes(requestor, property, target, extra);
            return true;
        }
        if (target == StringType || target == _plain)
        {
            X.WriteBytes(requestor, property, target, Latin1(text));
            return true;
        }
        return false;
    }

    private static byte[] Latin1(string text) =>
        [.. text.EnumerateRunes().Select(rune => rune.Value <= 0xFF ? (byte)rune.Value : (byte)'?')];
}
