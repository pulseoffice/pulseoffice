using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Shell;

public sealed record WorkSession(string Name, IReadOnlyList<string> Paths);

public interface IWorkSessionStore
{
    IReadOnlyList<string> Last { get; }

    IReadOnlyList<WorkSession> Named { get; }

    void RememberLast(IReadOnlyList<string> paths);

    void Save(WorkSession session);

    bool Delete(string name);
}

public sealed class JsonWorkSessionStore : IWorkSessionStore
{
    private readonly string _path;
    private readonly ILogger<JsonWorkSessionStore> _logger;
    private readonly Lock _gate = new();
    private Stored _stored;

    public JsonWorkSessionStore(string path, ILogger<JsonWorkSessionStore> logger)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _stored = Load();
    }

    public IReadOnlyList<string> Last
    {
        get { lock (_gate) return _stored.Last; }
    }

    public IReadOnlyList<WorkSession> Named
    {
        get { lock (_gate) return [.. _stored.Named.OrderBy(session => session.Name, StringComparer.CurrentCultureIgnoreCase)]; }
    }

    public void RememberLast(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        lock (_gate) _stored = _stored with { Last = [.. paths.Distinct(StringComparer.Ordinal)] };
        Write();
    }

    public void Save(WorkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(session.Name);
        var named = session with { Name = session.Name.Trim(), Paths = [.. session.Paths.Distinct(StringComparer.Ordinal)] };
        lock (_gate)
            _stored = _stored with { Named = [.. _stored.Named.Where(existing => !SameName(existing.Name, named.Name)), named] };
        Write();
    }

    public bool Delete(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_gate)
        {
            if (!_stored.Named.Any(session => SameName(session.Name, name))) return false;
            _stored = _stored with { Named = [.. _stored.Named.Where(session => !SameName(session.Name, name))] };
        }
        Write();
        return true;
    }

    private static bool SameName(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private Stored Load()
    {
        try
        {
            if (!File.Exists(_path)) return Stored.Empty;
            var read = JsonSerializer.Deserialize<Stored>(File.ReadAllText(_path));
            return read is null ? Stored.Empty : new Stored(
                [.. (read.Last ?? []).Where(path => !string.IsNullOrWhiteSpace(path))],
                [.. (read.Named ?? []).Where(session => !string.IsNullOrWhiteSpace(session.Name))
                    .Select(session => session with { Paths = [.. (session.Paths ?? []).Where(path => !string.IsNullOrWhiteSpace(path))] })]);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _logger.LogWarning(ex, "Unreadable work sessions file: starting empty");
            return Stored.Empty;
        }
    }

    private void Write()
    {
        var temporary = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            Stored snapshot;
            lock (_gate) snapshot = _stored;
            File.WriteAllText(temporary, JsonSerializer.Serialize(snapshot));
            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not save work sessions");
        }
    }

    private sealed record Stored(
        [property: JsonPropertyName("last")] IReadOnlyList<string> Last,
        [property: JsonPropertyName("named")] IReadOnlyList<WorkSession> Named)
    {
        public static Stored Empty { get; } = new([], []);
    }
}

public interface IOpenDocumentPaths
{
    IReadOnlyList<string> Current();
}

public sealed class WindowOpenDocumentPaths(IShellWindowFocus focus) : IOpenDocumentPaths
{
    public IReadOnlyList<string> Current() =>
        [.. focus.Scopes
            .SelectMany(scope => scope.Workspace.Documents)
            .Where(document => !document.IsLoading && !document.IsHostBound && document.Path is { Length: > 0 })
            .Select(document => document.Path!)
            .Distinct(StringComparer.Ordinal)];
}
