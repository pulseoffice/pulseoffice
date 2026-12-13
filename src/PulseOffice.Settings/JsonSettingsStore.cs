using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Settings;

public sealed class JsonSettingsStore : IReloadingSettingsStore, IDisposable
{
    private readonly ConcurrentDictionary<string, JsonElement> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _changed = new(StringComparer.Ordinal);
    private readonly string _path;
    private readonly ILogger<JsonSettingsStore> _logger;
    private readonly Lock _gate = new();
    private readonly ITimer _timer;
    private readonly IDisposable _watch;
    private volatile bool _disposed;

    private static readonly TimeSpan WriteDelay = TimeSpan.FromMilliseconds(600);

    public JsonSettingsStore(SettingScope scope, string path, TimeProvider time, ILogger<JsonSettingsStore> logger)
        : this(scope, path, time, logger, new NoSettingsFileMonitor())
    {
    }

    public JsonSettingsStore(
        SettingScope scope,
        string path,
        TimeProvider time,
        ILogger<JsonSettingsStore> logger,
        ISettingsFileMonitor monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(time);
        Scope = scope;
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _timer = time.CreateTimer(_ => FlushScheduled(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        Load();
        _watch = WatchOrContinue(monitor);
    }

    private IDisposable WatchOrContinue(ISettingsFileMonitor monitor)
    {
        try
        {
            return monitor.Watch(_path, Reload);
        }
        catch (IOException failure)
        {
            _logger.LogWarning(failure, "Settings changes made by other instances are not followed: {Path} cannot be watched", _path);
            return new NoSettingsFileMonitor().Watch(_path, Reload);
        }
    }

    public SettingScope Scope { get; }

    public event EventHandler<SettingsReloadedEventArgs>? Reloaded;

    public IReadOnlyList<string> Reload()
    {
        if (_disposed) return [];

        List<string> changed = [];
        lock (_gate)
        {
            if (OnDiskQuietly() is not { } stored) return [];

            foreach (var (key, value) in stored)
            {
                if (_changed.Contains(key)) continue;
                if (_values.TryGetValue(key, out var current) && current.GetRawText() == value.GetRawText()) continue;
                _values[key] = value;
                changed.Add(key);
            }

            foreach (var key in _values.Keys)
            {
                if (_changed.Contains(key) || stored.ContainsKey(key)) continue;
                if (_values.TryRemove(key, out _)) changed.Add(key);
            }
        }

        if (changed.Count > 0)
        {
            _logger.LogInformation("Reloaded {Count} settings another instance wrote to {Path}", changed.Count, _path);
            Reloaded?.Invoke(this, new SettingsReloadedEventArgs(changed));
        }

        return changed;
    }

    private Dictionary<string, JsonElement>? OnDiskQuietly()
    {
        try
        {
            if (!File.Exists(_path)) return null;
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(_path)) is { } stored
                ? new Dictionary<string, JsonElement>(stored, StringComparer.Ordinal)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public IReadOnlyCollection<string> Keys => _values.Keys.ToList();

    public bool TryGet(string key, out object? value)
    {
        if (_values.TryGetValue(key, out var element))
        {
            value = FromJson(element);
            return true;
        }

        value = null;
        return false;
    }

    public void Set(string key, object? value)
    {
        _values[key] = ToJson(value);
        lock (_gate) _changed.Add(key);
        Schedule();
    }

    public void Remove(string key)
    {
        _values.TryRemove(key, out _);
        lock (_gate) _changed.Add(key);
        Schedule();
    }

    public void Flush()
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);

                var temporary = $"{_path}.{Guid.NewGuid():N}.tmp";
                var json = JsonSerializer.Serialize(Merged(), new JsonSerializerOptions { WriteIndented = true });

                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(System.Text.Encoding.UTF8.GetBytes(json));
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, _path, overwrite: true);
                _changed.Clear();
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Could not save settings to {Path}", _path);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Permission denied saving settings to {Path}", _path);
            }
        }
    }

    private Dictionary<string, JsonElement> Merged()
    {
        if (OnDisk() is not { } merged) return _values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        foreach (var key in _changed)
        {
            if (_values.TryGetValue(key, out var value)) merged[key] = value;
            else merged.Remove(key);
        }

        return merged;
    }

    private Dictionary<string, JsonElement>? OnDisk()
    {
        try
        {
            if (File.Exists(_path) && JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(_path)) is { } stored)
                return new Dictionary<string, JsonElement>(stored, StringComparer.Ordinal);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Settings at {Path} became unreadable: overwriting them with this instance's values", _path);
        }

        return null;
    }

    private void FlushScheduled()
    {
        lock (_gate)
        {
            if (_disposed) return;
            Flush();
        }
    }

    private void Schedule()
    {
        if (_disposed)
        {
            Flush();
            return;
        }

        try
        {
            _timer.Change(WriteDelay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            Flush();
        }
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(_path));
            if (parsed is null) return;

            foreach (var (key, value) in parsed) _values[key] = value;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Unreadable settings at {Path}: falling back to defaults", _path);
            PreserveCorrupt();
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Could not read settings from {Path}", _path);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Permission denied reading settings from {Path}", _path);
        }
    }

    private void PreserveCorrupt()
    {
        try
        {
            File.Copy(_path, _path + ".corrupt", overwrite: true);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Could not keep a copy of the unreadable settings at {Path}", _path);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Permission denied keeping a copy of the unreadable settings at {Path}", _path);
        }
    }

    private static JsonElement ToJson(object? value) =>
    JsonSerializer.SerializeToElement(value);

    private static object? FromJson(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => element.GetString(),

        JsonValueKind.Number => element.TryGetInt64(out var integer) ? (object)integer : element.GetDouble(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => element.ToString(),
    };

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _watch.Dispose();
        _timer.Dispose();
        Flush();
    }
}
