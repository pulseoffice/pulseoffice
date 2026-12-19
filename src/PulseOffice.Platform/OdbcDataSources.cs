namespace PulseOffice.Platform;

public sealed record OdbcDataSource(string Name, string Driver, bool System);

public interface IOdbcDataSources
{
    IReadOnlyList<OdbcDataSource> List();
}

public interface IOdbcIniReader
{
    IReadOnlyList<(string Name, string Driver)> Read(string text);
}

public sealed class OdbcIniReader : IOdbcIniReader
{
    private const string Listing = "ODBC Data Sources";

    public IReadOnlyList<(string Name, string Driver)> Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var sections = new List<string>();
        var listed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var drivers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? section = null;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';') continue;
            if (line[0] == '[' && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                if (!section.Equals(Listing, StringComparison.OrdinalIgnoreCase) && !section.Equals("ODBC", StringComparison.OrdinalIgnoreCase))
                    sections.Add(section);
                continue;
            }
            var equals = line.IndexOf('=', StringComparison.Ordinal);
            if (section is null || equals <= 0) continue;
            var key = line[..equals].Trim();
            var value = line[(equals + 1)..].Trim();
            if (section.Equals(Listing, StringComparison.OrdinalIgnoreCase)) listed[key] = value;
            else if (key.Equals("Driver", StringComparison.OrdinalIgnoreCase)) drivers[section] = value;
        }

        return [.. sections.Concat(listed.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => (name, listed.GetValueOrDefault(name) ?? drivers.GetValueOrDefault(name) ?? string.Empty))];
    }
}

public sealed class UnixOdbcDataSources(IEnvironmentVariables environment, IOdbcIniReader reader, PlatformFamily family) : IOdbcDataSources
{
    public IReadOnlyList<OdbcDataSource> List()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var user = environment.Get("ODBCINI") is { Length: > 0 } named ? [named] : family == PlatformFamily.MacOS
            ? new[] { Path.Combine(home, "Library", "ODBC", "odbc.ini"), Path.Combine(home, ".odbc.ini") }
            : [Path.Combine(home, ".odbc.ini")];
        var systemFolder = environment.Get("ODBCSYSINI") is { Length: > 0 } folder ? folder : family == PlatformFamily.MacOS ? "/Library/ODBC" : "/etc";

        return [.. user.SelectMany(path => Read(path, system: false))
            .Concat(Read(Path.Combine(systemFolder, "odbc.ini"), system: true))
            .DistinctBy(source => source.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(source => source.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    private IEnumerable<OdbcDataSource> Read(string path, bool system)
    {
        string text;
        try
        {
            if (!File.Exists(path)) return [];
            text = File.ReadAllText(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return [];
        }
        return reader.Read(text).Select(entry => new OdbcDataSource(entry.Name, entry.Driver, system));
    }
}

public sealed class WindowsOdbcDataSources : IOdbcDataSources
{
    private const string ListingKey = @"Software\ODBC\ODBC.INI\ODBC Data Sources";

    public IReadOnlyList<OdbcDataSource> List() => OperatingSystem.IsWindows() ? Registered() : [];

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static List<OdbcDataSource> Registered()
    {
        var found = new List<OdbcDataSource>();
        foreach (var (hive, system) in new[] { (Microsoft.Win32.Registry.CurrentUser, false), (Microsoft.Win32.Registry.LocalMachine, true) })
        {
            using var key = hive.OpenSubKey(ListingKey);
            if (key is null) continue;
            found.AddRange(key.GetValueNames().Where(name => name.Length > 0)
                .Select(name => new OdbcDataSource(name, key.GetValue(name) as string ?? string.Empty, system)));
        }
        return [.. found.DistinctBy(source => source.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(source => source.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
