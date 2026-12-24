namespace PulseOffice.Platform;

public interface ITemporaryFiles
{
    string NewFolder(string prefix);

    bool Contains(string path) => false;
}

public sealed class TemporaryFiles : ITemporaryFiles, IDisposable
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const string LockName = "session.lock";

    private readonly string _root;
    private readonly string _session;
    private readonly Lock _gate = new();
    private FileStream? _lock;

    public TemporaryFiles() : this(Path.Combine(Path.GetTempPath(), $"pulseoffice-{Environment.UserName}"))
    {
    }

    public TemporaryFiles(string root)
    {
        _root = Private(root);
        _session = Path.Combine(_root, $"session-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Cleanup = Task.Run(SweepQuietly);
    }

    public Task Cleanup { get; }

    public string NewFolder(string prefix)
    {
        CreatePrivate(_session);
        HoldLock();
        var folder = Path.Combine(_session, $"{prefix}{Guid.NewGuid():N}");
        CreatePrivate(folder);
        return folder;
    }

    public bool Contains(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _lock?.Dispose();
            _lock = null;
        }

        Delete(_session);
    }

    private void HoldLock()
    {
        lock (_gate)
        {
            if (_lock is not null) return;
            try
            {
                _lock = new FileStream(Path.Combine(_session, LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private string Private(string root)
    {
        if (Usable(root)) return root;
        var fresh = $"{root}-{Guid.NewGuid():N}";
        CreatePrivate(fresh);
        return fresh;
    }

    private bool Usable(string root)
    {
        try
        {
            if (new DirectoryInfo(root).LinkTarget is not null) return false;
            CreatePrivate(root);
            if (new DirectoryInfo(root).LinkTarget is not null) return false;
            if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(root) & ~OwnerOnly) != 0) return false;
            _ = Directory.EnumerateFileSystemEntries(root).Any();
            var probe = Path.Combine(root, $"probe-{Guid.NewGuid():N}");
            Directory.CreateDirectory(probe);
            Directory.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void CreatePrivate(string folder)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, OwnerOnly);
    }

    private void SweepQuietly()
    {
        try
        {
            if (!Directory.Exists(_root)) return;
            foreach (var folder in Directory.EnumerateDirectories(_root, "session-*"))
                if (!string.Equals(folder, _session, StringComparison.Ordinal) && !LockHeld(folder) && !OwnerAlive(folder))
                    Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
        }
    }

    private bool LockHeld(string folder)
    {
        var path = Path.Combine(folder, LockName);
        if (!File.Exists(path)) return false;
        try
        {
            using var probe = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private bool OwnerAlive(string folder)
    {
        var parts = Path.GetFileName(folder).Split('-');
        if (parts.Length < 2 || !int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id))
            return false;

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private void Delete(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
