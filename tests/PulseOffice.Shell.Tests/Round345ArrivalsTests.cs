using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round345ArrivalsTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulse-r345-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Router : IDocumentOpenRouter
    {
        public bool CanOpen(string path) => path.EndsWith(".odt", StringComparison.Ordinal);

        public Task OpenAsync(string path, CancellationToken ct = default) => Task.CompletedTask;

        public Task OpenDialogAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default) => Task.FromResult(false);

        public Task EditAsync(string path, CancellationToken ct = default) => Task.CompletedTask;

        public OpenDocument? FindOpen(string path) => null;
    }

    [Fact]
    public async Task Handed_over_files_that_cannot_open_are_reported()
    {
        var markdown = Path.Combine(_folder, "note.md");
        await File.WriteAllTextAsync(markdown, "# x", TestContext.Current.CancellationToken);
        var center = new NotificationCenter(TimeProvider.System);
        var texts = new FakeTextCatalog();
        texts.Add("shell.arrivals.missing", "missing {0}");
        texts.Add("shell.arrivals.unsupported", "unsupported {0}");
        var arrivals = new DocumentArrivals(new Router(), TimeProvider.System, center, texts, NullLogger<DocumentArrivals>.Instance, new ImmediateQuiet());

        await arrivals.OpenAsync([markdown, Path.Combine(_folder, "gone.odt")], TestContext.Current.CancellationToken);

        Assert.Equal(["missing gone.odt", "unsupported note.md"], center.Visible.Select(entry => entry.Notification.Message).Order());
        Assert.All(center.Visible, entry => Assert.Equal(NotificationSeverity.Warning, entry.Notification.Severity));
    }
}
