using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class LegacyDesktopIntegrationCleanupTests : IDisposable
{
    private readonly string _root = PulseOffice.Testing.TestTemp.CreateFolder("pulse-legacy-cleanup-").FullName;
    private readonly RecordingProcesses _processes = new();

    private string Home => Path.Combine(_root, "home");
    private string DataHome => Path.Combine(Home, ".local", "share");
    private string Configuration => Path.Combine(_root, "config");
    private string Launcher => Path.Combine(DataHome, "PulseOffice", "launch");
    private string PathFile => Path.Combine(DataHome, "PulseOffice", "appimage-path");
    private string DesktopFile => Path.Combine(DataHome, "applications", "io.pulseoffice.PulseOffice.desktop");
    private string Icon => Path.Combine(DataHome, "icons", "hicolor", "256x256", "apps", "io.pulseoffice.PulseOffice.png");
    private string Preferences => Path.Combine(Configuration, "desktop-integration.json");
    private string AppImage => Path.Combine(Home, "Applications", "PulseOffice-0.13.0-x86_64.AppImage");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private LinuxLegacyDesktopIntegrationCleanup Cleanup() => new(
        new Variables(new Dictionary<string, string> { ["HOME"] = Home }),
        _processes,
        Configuration,
        NullLogger<LinuxLegacyDesktopIntegrationCleanup>.Instance);

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private void WriteLegacyFiles(string exec)
    {
        Write(Launcher, $"#!/bin/sh\nconfig='{PathFile}'\n*) message=\"PulseOffice cannot be found: it was moved or deleted. Do you want to look for it?\"\n");
        Write(PathFile, AppImage + "\n");
        Write(DesktopFile, $"[Desktop Entry]\nType=Application\nName=PulseOffice\n{exec}\nIcon=io.pulseoffice.PulseOffice\n");
        Write(Icon, "png");
        Write(Preferences, "{\"declined\":false}");
        Write(AppImage, "image");
    }

    [Fact]
    public async Task Removes_what_the_old_integration_wrote_and_keeps_the_appimage()
    {
        WriteLegacyFiles($"Exec=\"{Launcher}\" %F");

        await Cleanup().RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.False(File.Exists(Launcher));
        Assert.False(File.Exists(PathFile));
        Assert.False(File.Exists(DesktopFile));
        Assert.False(File.Exists(Icon));
        Assert.False(File.Exists(Preferences));
        Assert.True(File.Exists(AppImage));
        Assert.Equal(["update-desktop-database", "gtk-update-icon-cache"], _processes.Commands);
    }

    [Fact]
    public async Task Keeps_a_foreign_entry_with_the_same_id_and_its_icon()
    {
        WriteLegacyFiles($"Exec={AppImage} %U");

        await Cleanup().RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.True(File.Exists(DesktopFile));
        Assert.True(File.Exists(Icon));
        Assert.True(File.Exists(AppImage));
        Assert.False(File.Exists(Launcher));
        Assert.Empty(_processes.Commands);
    }

    [Fact]
    public async Task Keeps_a_launcher_it_did_not_write()
    {
        Write(Launcher, "#!/bin/sh\nexec something\n");

        await Cleanup().RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Launcher));
    }

    [Fact]
    public async Task Runs_only_once_and_tolerates_missing_folders()
    {
        await Cleanup().RunOnceAsync(TestContext.Current.CancellationToken);
        WriteLegacyFiles($"Exec=\"{Launcher}\" %F");

        await Cleanup().RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Launcher));
        Assert.True(File.Exists(DesktopFile));
        Assert.Empty(_processes.Commands);
    }

    private sealed class Variables(IReadOnlyDictionary<string, string> values) : IEnvironmentVariables
    {
        public string? Get(string name) => values.GetValueOrDefault(name);
    }

    private sealed class RecordingProcesses : IExternalProcess
    {
        public List<string> Commands { get; } = [];

        public Task<ProcessOutcome?> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            IReadOnlyDictionary<string, string>? environment = null,
            string? input = null,
            CancellationToken ct = default)
        {
            Commands.Add(executable);
            return Task.FromResult<ProcessOutcome?>(new ProcessOutcome(0, "", ""));
        }
    }
}
