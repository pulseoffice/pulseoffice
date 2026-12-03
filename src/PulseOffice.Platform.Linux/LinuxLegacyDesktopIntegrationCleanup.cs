using System.Text;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.Platform.Linux;

public sealed class LinuxLegacyDesktopIntegrationCleanup(
    IEnvironmentVariables environment,
    IExternalProcess processes,
    string configurationDirectory,
    ILogger<LinuxLegacyDesktopIntegrationCleanup> logger) : ILegacyDesktopIntegrationCleanup
{
    private const string ApplicationId = "io.pulseoffice.PulseOffice";
    private const string DoneMarker = "legacy-desktop-integration-cleaned";
    private const string PreferencesFile = "desktop-integration.json";
    private const string LauncherShebang = "#!/bin/sh";
    private const string LauncherSignature = "PulseOffice cannot be found: it was moved or deleted.";

    private string Home => environment.Get("HOME") is { Length: > 0 } home
        ? home
        : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private string DataHome => environment.Get("XDG_DATA_HOME") is { Length: > 0 } data && Path.IsPathFullyQualified(data)
        ? data
        : Path.Combine(Home, ".local", "share");

    private string OwnFolder => Path.Combine(DataHome, "PulseOffice");

    private string LauncherFile => Path.Combine(OwnFolder, "launch");

    private string PathFile => Path.Combine(OwnFolder, "appimage-path");

    private string DesktopFolder => Path.Combine(DataHome, "applications");

    private string DesktopFile => Path.Combine(DesktopFolder, ApplicationId + ".desktop");

    private string IconFolder => Path.Combine(DataHome, "icons", "hicolor");

    private string IconFile => Path.Combine(IconFolder, "256x256", "apps", ApplicationId + ".png");

    private string MarkerFile => Path.Combine(configurationDirectory, DoneMarker);

    public async Task RunOnceAsync(CancellationToken ct = default)
    {
        try
        {
            if (File.Exists(MarkerFile)) return;
            var desktopRemoved = await CleanAsync(ct).ConfigureAwait(false);
            if (desktopRemoved) await RefreshMenuCachesAsync(ct).ConfigureAwait(false);
            Directory.CreateDirectory(configurationDirectory);
            await File.WriteAllTextAsync(MarkerFile, DateTimeOffset.UtcNow.ToString("O") + "\n", ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogWarning(ex, "Cleanup of the legacy desktop integration did not complete");
        }
    }

    private async Task<bool> CleanAsync(CancellationToken ct)
    {
        var launcherIsOurs = await IsOurLauncherAsync(ct).ConfigureAwait(false);
        var desktopIsOurs = await IsOurDesktopEntryAsync(ct).ConfigureAwait(false);
        if (desktopIsOurs)
        {
            Remove(DesktopFile);
            Remove(IconFile);
        }
        if (launcherIsOurs) Remove(LauncherFile);
        Remove(PathFile);
        Remove(Path.Combine(configurationDirectory, PreferencesFile));
        RemoveFolderIfEmpty(OwnFolder);
        return desktopIsOurs;
    }

    private async Task<bool> IsOurLauncherAsync(CancellationToken ct)
    {
        if (!File.Exists(LauncherFile) || new FileInfo(LauncherFile).Length > 64 * 1024) return false;
        var text = await File.ReadAllTextAsync(LauncherFile, ct).ConfigureAwait(false);
        return text.StartsWith(LauncherShebang, StringComparison.Ordinal)
               && text.Contains(LauncherSignature, StringComparison.Ordinal)
               && text.Contains("config='", StringComparison.Ordinal);
    }

    private async Task<bool> IsOurDesktopEntryAsync(CancellationToken ct)
    {
        if (!File.Exists(DesktopFile) || new FileInfo(DesktopFile).Length > 64 * 1024) return false;
        var lines = await File.ReadAllLinesAsync(DesktopFile, ct).ConfigureAwait(false);
        var expected = $"Exec=\"{ExecArgument(LauncherFile)}\" %F";
        return lines.Any(line => string.Equals(line.Trim(), expected, StringComparison.Ordinal));
    }

    private void Remove(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            File.Delete(path);
            logger.LogInformation("Removed {Path} left by the legacy desktop integration", path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove {Path} left by the legacy desktop integration", path);
        }
    }

    private void RemoveFolderIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove the empty folder {Path}", folder);
        }
    }

    private async Task RefreshMenuCachesAsync(CancellationToken ct)
    {
        await RunAsync("update-desktop-database", [DesktopFolder], ct).ConfigureAwait(false);
        if (Directory.Exists(IconFolder))
            await RunAsync("gtk-update-icon-cache", ["-q", "-t", IconFolder], ct).ConfigureAwait(false);
    }

    private async Task RunAsync(string executable, IReadOnlyList<string> arguments, CancellationToken ct)
    {
        try
        {
            var outcome = await processes.RunAsync(executable, arguments, ct: ct).ConfigureAwait(false);
            if (outcome is { Succeeded: false })
                logger.LogWarning("{Command} failed: {Reason}", executable, outcome.Explanation(executable));
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            logger.LogWarning(ex, "{Command} could not run", executable);
        }
    }

    private static string ExecArgument(string path)
    {
        var quoted = new StringBuilder(path.Length + 8);
        foreach (var character in path)
        {
            if (character is '"' or '`' or '$' or '\\') quoted.Append('\\');
            quoted.Append(character);
        }
        return quoted.ToString()
            .Replace("%", "%%", StringComparison.Ordinal)
            .Replace("\\", "\\\\", StringComparison.Ordinal);
    }
}
