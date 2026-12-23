using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.UI.Controls.Tests.Objects;

public sealed class ExternalEditWatcherTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("edit-watch-").FullName;
    private readonly ManualTime _time = new();

    [Fact]
    public void A_locked_file_is_read_at_a_later_tick_and_reported_once()
    {
        var file = Path.Combine(_folder, "note.txt");
        File.WriteAllText(file, "one");
        List<byte[]> seen = [];
        using var watcher = new ExternalEditWatcher(_time);
        watcher.Watch(file, seen.Add);

        _time.Tick();
        Assert.Empty(seen);

        using (var writer = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            writer.Write("changed"u8);
            writer.Flush();
            _time.Tick();
            Assert.Empty(seen);
        }

        _time.Tick();
        _time.Tick();
        Assert.Equal("changed"u8.ToArray(), Assert.Single(seen));
    }

    public void Dispose() => Directory.Delete(_folder, true);

    private sealed class ManualTime : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(() => callback(state));
            _timers.Add(timer);
            return timer;
        }

        public void Tick()
        {
            foreach (var timer in _timers.ToList()) timer.Fire();
        }
    }

    private sealed class ManualTimer(Action fire) : ITimer
    {
        private bool _disposed;

        public void Fire()
        {
            if (!_disposed) fire();
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() => _disposed = true;

        public ValueTask DisposeAsync()
        {
            _disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
