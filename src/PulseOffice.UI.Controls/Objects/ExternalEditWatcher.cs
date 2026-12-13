namespace PulseOffice.UI.Controls.Objects;

public interface IExternalEditWatcher
{
    void Watch(string file, Action<byte[]> onChanged);
}

public sealed class ExternalEditWatcher(TimeProvider time) : IExternalEditWatcher, IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly List<Follower> _followers = [];
    private readonly Lock _gate = new();

    public ExternalEditWatcher() : this(TimeProvider.System)
    {
    }

    public void Watch(string file, Action<byte[]> onChanged)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        ArgumentNullException.ThrowIfNull(onChanged);

        var follower = new Follower(file, onChanged, Forget);
        lock (_gate) _followers.Add(follower);
        follower.Start(time, Interval);
    }

    private void Forget(Follower follower)
    {
        lock (_gate) _followers.Remove(follower);
        follower.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var follower in _followers) follower.Dispose();
            _followers.Clear();
        }
    }

    private sealed class Follower(string file, Action<byte[]> onChanged, Action<Follower> finished) : IDisposable
    {
        private readonly (DateTime Written, long Length) _original = StateOf(file);
        private readonly Lock _gate = new();
        private ITimer? _timer;
        private bool _done;

        public void Start(TimeProvider time, TimeSpan interval) => _timer = time.CreateTimer(_ => Check(), null, interval, interval);

        private void Check()
        {
            byte[] bytes;
            lock (_gate)
            {
                if (_done || !File.Exists(file)) return;
                var before = StateOf(file);
                if (before == _original) return;

                try
                {
                    bytes = File.ReadAllBytes(file);
                }
                catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
                {
                    return;
                }

                if (bytes.Length == 0 || StateOf(file) != before) return;
                _done = true;
            }

            onChanged(bytes);
            finished(this);
        }

        public void Dispose() => _timer?.Dispose();

        private static (DateTime Written, long Length) StateOf(string path)
        {
            var info = new FileInfo(path);
            return info.Exists ? (info.LastWriteTimeUtc, info.Length) : default;
        }
    }
}
