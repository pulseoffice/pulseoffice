using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.Presentations.UI;

public sealed class ShowMediaCopies(ITemporaryFiles temporary, ILogger logger) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<byte[], string> _paths = new(ReferenceEqualityComparer.Instance);
    private string? _folder;
    private int _written;
    private bool _disposed;

    public int Count
    {
        get
        {
            lock (_gate) return _paths.Count;
        }
    }

    public string PathFor(byte[] data, string extension)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(extension);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_paths.TryGetValue(data, out var known) && File.Exists(known)) return known;
            _folder ??= temporary.NewFolder("show-media-");
            var suffix = extension.Length == 0 || extension.StartsWith('.') ? extension : $".{extension}";
            var path = Path.Combine(_folder, $"medium-{++_written}{suffix}");
            File.WriteAllBytes(path, data);
            _paths[data] = path;
            return path;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _paths.Clear();
            if (_folder is null) return;
            try
            {
                Directory.Delete(_folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug("Slide show media copies kept until exit: {Reason}", ex.GetType().Name);
            }
        }
    }
}
