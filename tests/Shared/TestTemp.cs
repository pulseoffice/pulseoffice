using System.Diagnostics;
using System.Globalization;

namespace PulseOffice.Testing;

public static class TestTemp
{
    private const string Prefix = "pulse-test-";

    private static readonly Lazy<string> RootFolder = new(CreateRoot, LazyThreadSafetyMode.ExecutionAndPublication);

    public static string Root => RootFolder.Value;

    public static string SystemTemp => Path.GetTempPath();

    public static DirectoryInfo CreateFolder(string? prefix = null) =>
        OwnerOnly(Path.Combine(Root, (prefix ?? string.Empty) + Path.GetRandomFileName().Replace(".", string.Empty, StringComparison.Ordinal)));

    private static DirectoryInfo OwnerOnly(string path) =>
        OperatingSystem.IsWindows()
            ? Directory.CreateDirectory(path)
            : Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

    public static string CreateFile()
    {
        var path = Path.Combine(Root, Path.GetRandomFileName());
        File.WriteAllBytes(path, []);
        return path;
    }

    internal static void RemoveRoot()
    {
        if (RootFolder.IsValueCreated) Remove(RootFolder.Value);
    }

    private static string CreateRoot()
    {
        RemoveAbandoned();
        var root = Path.Combine(SystemTemp, string.Create(CultureInfo.InvariantCulture, $"{Prefix}{Environment.ProcessId}-{Path.GetRandomFileName().Replace(".", string.Empty, StringComparison.Ordinal)}"));
        OwnerOnly(root);
        return root;
    }

    private static void RemoveAbandoned()
    {
        foreach (var folder in Directory.EnumerateDirectories(SystemTemp, Prefix + "*"))
        {
            var owner = Path.GetFileName(folder)[Prefix.Length..].Split('-')[0];
            if (int.TryParse(owner, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) && !IsRunning(pid)) Remove(folder);
        }
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static void Remove(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

public sealed class TempFolder : IDisposable
{
    public TempFolder(string? prefix = null) => Path = TestTemp.CreateFolder(prefix).FullName;

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

public static class TestDataHome
{
    public const string Variable = "PULSEOFFICE_DATA_HOME";

    private static readonly Lazy<string> Home = new(() => TestTemp.CreateFolder("data-home-").FullName, LazyThreadSafetyMode.ExecutionAndPublication);

    public static string Folder => Home.Value;

    public static void Restore() => Environment.SetEnvironmentVariable(Variable, Folder);
}

public sealed class TestTempCleanup : IDisposable
{
    public TestTempCleanup()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TestDataHome.Variable))) TestDataHome.Restore();
    }

    public void Dispose() => TestTemp.RemoveRoot();
}
