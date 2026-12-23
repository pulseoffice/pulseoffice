using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public class TemporaryFilesTests
{
    [Fact]
    public void AllUscitaLaCartellaDellaSessioneSparisce()
    {
        var root = PulseOffice.Testing.TestTemp.CreateFolder("qo-temp-test-").FullName;

        try
        {
            string folder;
            using (var files = new TemporaryFiles(root))
            {
                folder = files.NewFolder("print-");
                File.WriteAllText(Path.Combine(folder, "a.pdf"), "x");
            }

            Assert.False(Directory.Exists(folder));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Sessions_of_dead_processes_are_cleaned_at_start_whatever_their_age()
    {
        var root = PulseOffice.Testing.TestTemp.CreateFolder("qo-temp-test-").FullName;

        try
        {
            var dead = Directory.CreateDirectory(Path.Combine(root, "session-2147483647-dead")).FullName;
            File.WriteAllText(Path.Combine(dead, "session.lock"), string.Empty);
            var legacy = Directory.CreateDirectory(Path.Combine(root, "session-2147483646-legacy")).FullName;
            var locked = Directory.CreateDirectory(Path.Combine(root, "session-2147483645-locked")).FullName;
            using var held = new FileStream(Path.Combine(locked, "session.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            var alive = Directory.CreateDirectory(Path.Combine(root, $"session-{Environment.ProcessId}-alive")).FullName;
            File.WriteAllText(Path.Combine(alive, "open.pdf"), "x");

            using var files = new TemporaryFiles(root);
            await files.Cleanup.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.False(Directory.Exists(dead));
            Assert.False(Directory.Exists(legacy));
            Assert.True(Directory.Exists(locked));
            Assert.True(File.Exists(Path.Combine(alive, "open.pdf")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task A_live_session_holds_its_lock_against_another_instance()
    {
        var root = PulseOffice.Testing.TestTemp.CreateFolder("qo-temp-test-").FullName;

        try
        {
            using var first = new TemporaryFiles(root);
            var folder = first.NewFolder("print-");

            using var second = new TemporaryFiles(root);
            await second.Cleanup.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.True(Directory.Exists(folder));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void UnaRadiceCheEUnCollegamentoNonOspitaIFileDellaSessione()
    {
        if (OperatingSystem.IsWindows()) return;
        var target = PulseOffice.Testing.TestTemp.CreateFolder("qo-temp-target-").FullName;
        var link = target + "-link";
        Directory.CreateSymbolicLink(link, target);

        try
        {
            using var files = new TemporaryFiles(link);
            var folder = files.NewFolder("print-");

            Assert.False(folder.StartsWith(link + Path.DirectorySeparatorChar, StringComparison.Ordinal));
            Assert.Empty(Directory.EnumerateFileSystemEntries(target));
            Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(folder)!)!, recursive: true);
        }
        finally
        {
            Directory.Delete(link);
            Directory.Delete(target, recursive: true);
        }
    }

    [Fact]
    public void UnaRadiceApertaAGliAltriUtentiNonOspitaIFileDellaSessione()
    {
        if (OperatingSystem.IsWindows()) return;
        var shared = PulseOffice.Testing.TestTemp.CreateFolder("qo-temp-shared-").FullName;
        File.SetUnixFileMode(shared, (UnixFileMode)0b111_111_111);

        try
        {
            using var files = new TemporaryFiles(shared);
            var folder = files.NewFolder("print-");

            Assert.False(folder.StartsWith(shared + Path.DirectorySeparatorChar, StringComparison.Ordinal));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
            Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(folder)!)!, recursive: true);
        }
        finally
        {
            Directory.Delete(shared, recursive: true);
        }
    }

    [Fact]
    public void UnaRadiceIlleggibileNonFaCadereLAvvio()
    {
        if (OperatingSystem.IsWindows()) return;
        var locked = PulseOffice.Testing.TestTemp.CreateFolder("qo-temp-locked-").FullName;
        File.SetUnixFileMode(locked, UnixFileMode.None);

        try
        {
            using var files = new TemporaryFiles(locked);
            var folder = files.NewFolder("print-");

            Assert.True(Directory.Exists(folder));
            Assert.False(folder.StartsWith(locked + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(locked, recursive: true);
            foreach (var fresh in Directory.EnumerateDirectories(Path.GetDirectoryName(locked)!, Path.GetFileName(locked) + "-*"))
                Directory.Delete(fresh, recursive: true);
        }
    }
}
