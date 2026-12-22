using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round340SelectionClipboardTests
{
    private const nint Ours = 7;
    private const nint Theirs = 9;
    private const nint Requestor = 11;
    private const nint Clipboard = 101;

    private sealed class Display : IEnvironmentVariables
    {
        public string? Get(string name) => name == "DISPLAY" ? ":0" : null;
    }

    private sealed class FakeConnection(bool takenAway) : IX11SelectionConnection, IX11SelectionConnectionFactory
    {
        private readonly ConcurrentQueue<nint[]> _events = new();
        private readonly Dictionary<string, nint> _atoms = new() { ["CLIPBOARD"] = Clipboard };
        private nint _owner;

        public TaskCompletionSource<nint[]> Notified { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IX11SelectionConnection Create() => this;

        public bool Open() => true;

        public void Close()
        {
        }

        public nint Window => Ours;

        public nint Atom(string name)
        {
            lock (_atoms)
            {
                if (!_atoms.TryGetValue(name, out var atom)) _atoms[name] = atom = 200 + _atoms.Count;
                return atom;
            }
        }

        public void SetOwner(nint selection)
        {
            _owner = takenAway ? Theirs : Ours;
            _events.Enqueue(Event(29, 5, selection));
            var request = Event(30, 5, Requestor);
            request[6] = selection;
            request[7] = Atom("UTF8_STRING");
            request[8] = Atom("PROBE");
            _events.Enqueue(request);
        }

        private static nint[] Event(int type, int slot, nint value)
        {
            var buffer = new nint[24];
            buffer[0] = type;
            buffer[slot] = value;
            return buffer;
        }

        public nint Owner(nint selection) => _owner;

        public void Convert(nint selection, nint target, nint property)
        {
        }

        public bool Pending() => !_events.IsEmpty;

        public void Next(nint[] buffer)
        {
            if (_events.TryDequeue(out var next)) next.CopyTo(buffer, 0);
        }

        public void Send(nint requestor, nint[] buffer) => Notified.TrySetResult([.. buffer]);

        public void Flush()
        {
        }

        public void WriteAtoms(nint requestor, nint property, nint[] values)
        {
        }

        public void WriteBytes(nint requestor, nint property, nint type, byte[] bytes)
        {
        }

        public string? ReadProperty(nint property, nint stringType) => null;
    }

    private static async Task<(X11SelectionClipboard Clipboard, nint[] Answer)> OwnAsync(bool takenAway)
    {
        var connection = new FakeConnection(takenAway);
        var clipboard = new X11SelectionClipboard(new Display(), NullLogger<X11SelectionClipboard>.Instance, connection, "CLIPBOARD");
        clipboard.Own("abc", new Dictionary<string, byte[]>());
        return (clipboard, await connection.Notified.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task A_stale_clear_after_taking_the_selection_again_keeps_the_copy()
    {
        var (clipboard, answer) = await OwnAsync(takenAway: false);
        using (clipboard)
        {
            Assert.NotEqual(0, answer[7]);
            Assert.True(clipboard.Owns);
        }
    }

    [Fact]
    public async Task A_clear_from_another_owner_drops_the_copy()
    {
        var (clipboard, answer) = await OwnAsync(takenAway: true);
        using (clipboard)
        {
            Assert.Equal(0, answer[7]);
            Assert.False(clipboard.Owns);
        }
    }
}
