using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.UI.Controls.Tests.Objects;

public sealed class EmbeddedFileLauncherTests : IDisposable
{
    private sealed class RecordingOpener : IShellOpener
    {
        public List<string> Opened { get; } = [];

        public OperationResult<bool> OpenUrl(string url) => OperationResult<bool>.Ok(true);

        public OperationResult<bool> OpenFile(string path)
        {
            Opened.Add(path);
            return OperationResult<bool>.Ok(true);
        }
    }

    private sealed class NativeOpener : IInAppFileOpener
    {
        public List<string> Opened { get; } = [];

        public bool CanOpen(string path) => path.EndsWith(".odt", StringComparison.Ordinal);

        public Task OpenAsync(string path, CancellationToken ct = default)
        {
            Opened.Add(path);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingWatcher : IExternalEditWatcher
    {
        public List<string> Watched { get; } = [];

        public void Watch(string file, Action<byte[]> onChanged) => Watched.Add(file);
    }

    private readonly NativeOpener _inApp = new();
    private readonly RecordingWatcher _watcher = new();
    private readonly TemporaryFiles _temporary = new();
    private readonly RecordingOpener _opener = new();

    public void Dispose() => _temporary.Dispose();

    [Theory]
    [InlineData("setup.exe")]
    [InlineData("Invoice.pdf.command")]
    [InlineData("run.sh")]
    [InlineData("launcher.desktop")]
    [InlineData("script.vbs")]
    [InlineData("Payload.app")]
    [InlineData("shortcut.lnk")]
    [InlineData("macro.docm")]
    [InlineData("page.html")]
    [InlineData("noextension")]
    [InlineData("../../evil.bat")]
    [InlineData("trailing.exe.")]
    public async Task An_embedded_file_that_can_run_code_is_never_handed_to_the_system(string name)
    {
        var launcher = new EmbeddedFileLauncher(_opener, _temporary, new ExecutableFileTypes(), _inApp, _watcher);

        var result = await launcher.OpenAsync(new byte[] { 1, 2, 3 }, name, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("OPEN004", result.Diagnostics[0].Code);
        Assert.Empty(_opener.Opened);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("folder/")]
    public async Task An_embedded_file_without_a_name_fails_with_a_diagnostic_instead_of_throwing(string name)
    {
        var launcher = new EmbeddedFileLauncher(_opener, _temporary, new ExecutableFileTypes(), _inApp, _watcher);

        var result = await launcher.OpenAsync(new byte[] { 1, 2, 3 }, name, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.NotEmpty(result.Diagnostics);
        Assert.Empty(_opener.Opened);
    }

    [Theory]
    [InlineData("photo.png")]
    [InlineData("clip.mp4")]
    [InlineData("report.pdf")]
    [InlineData("../../../escape.txt")]
    public async Task A_document_or_media_file_opens_inside_its_own_temporary_folder(string name)
    {
        var launcher = new EmbeddedFileLauncher(_opener, _temporary, new ExecutableFileTypes(), _inApp, _watcher);

        var result = await launcher.OpenAsync(new byte[] { 1, 2, 3 }, name, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        var opened = Assert.Single(_opener.Opened);
        Assert.Equal(Path.GetFileName(name), Path.GetFileName(opened));
        Assert.StartsWith(PulseOffice.Testing.TestTemp.SystemTemp.TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(opened), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Our_own_formats_open_in_this_instance_and_are_followed_for_saves()
    {
        var launcher = new EmbeddedFileLauncher(_opener, _temporary, new ExecutableFileTypes(), _inApp, _watcher);

        var native = await launcher.EditAsync(new byte[] { 1 }, "Report.odt", _ => { }, TestContext.Current.CancellationToken);
        var foreign = await launcher.EditAsync(new byte[] { 2 }, "Notes.pdf", _ => { }, TestContext.Current.CancellationToken);

        Assert.True(native.Succeeded && foreign.Succeeded);
        Assert.Equal("Report.odt", Path.GetFileName(Assert.Single(_inApp.Opened)));
        Assert.Equal("Notes.pdf", Path.GetFileName(Assert.Single(_opener.Opened)));
        Assert.Equal(2, _watcher.Watched.Count);
    }

    [Fact]
    public async Task Opening_an_embedded_document_the_app_reads_opens_it_in_this_instance()
    {
        var launcher = new EmbeddedFileLauncher(_opener, _temporary, new ExecutableFileTypes(), _inApp, _watcher);

        var result = await launcher.OpenAsync(new byte[] { 1, 2, 3 }, "Report.odt", TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Single(_inApp.Opened);
        Assert.Empty(_opener.Opened);
    }
}
