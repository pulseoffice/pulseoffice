using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round373ArrivalsBehindModalTests : IDisposable
{
    private readonly TempFolder _folder = new("r373-");

    public void Dispose() => _folder.Dispose();

    private sealed class Router : IDocumentOpenRouter
    {
        public List<string> Opened { get; } = [];

        public bool CanOpen(string path) => true;

        public Task OpenAsync(string path, CancellationToken ct = default)
        {
            Opened.Add(path);
            return Task.CompletedTask;
        }

        public Task OpenDialogAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default) => Task.FromResult(false);

        public Task EditAsync(string path, CancellationToken ct = default) => Task.CompletedTask;

        public OpenDocument? FindOpen(string path) => null;
    }

    private sealed class ModalOpen : IModalQuiet
    {
        public TaskCompletionSource Closed { get; } = new();

        public Task WaitAsync(CancellationToken ct) => Closed.Task;
    }

    [Fact]
    public async Task A_handed_over_document_waits_until_the_open_modal_closes()
    {
        var file = _folder.File("a.ods");
        await File.WriteAllTextAsync(file, "x", TestContext.Current.CancellationToken);
        var router = new Router();
        var modal = new ModalOpen();
        var arrivals = new DocumentArrivals(router, TimeProvider.System, new NotificationCenter(TimeProvider.System), new FakeTextCatalog(),
            NullLogger<DocumentArrivals>.Instance, modal);

        var opening = arrivals.OpenAsync([file], TestContext.Current.CancellationToken);
        Assert.Empty(router.Opened);

        modal.Closed.SetResult();
        await opening;
        Assert.Equal([file], router.Opened);
    }
}
