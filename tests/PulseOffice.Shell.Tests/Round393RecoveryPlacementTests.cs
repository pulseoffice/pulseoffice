using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round393RecoveryPlacementTests : IDisposable
{
    private readonly string _directory = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-r393-" + Guid.NewGuid().ToString("N"));

    private sealed class Provider : IDocumentSnapshotProvider
    {
        public ModuleKind Module => ModuleKind.Sheets;

        public IRecoveryCapture Capture(OpenDocument document) => new DelegateCapture(document.Model, async (_, destination, ct) => await destination.WriteAsync(new byte[] { 1 }, ct));

        public Task<OpenDocument?> RestoreAsync(Stream source, string title, CancellationToken ct = default) => Task.FromResult<OpenDocument?>(null);
    }

    private sealed class Tabs(List<OpenDocument> order) : IRecoveryPlacement
    {
        public OpenDocument? Active { get; set; }

        public RecoveryPlace? PlaceOf(OpenDocument document) => new(order.IndexOf(document), ReferenceEquals(Active, document));
    }

    [Fact]
    public async Task Switching_and_moving_tabs_rewrites_the_manifests_without_a_new_snapshot()
    {
        var ct = TestContext.Current.CancellationToken;
        var ledger = Document("Ledger1");
        var folio = Document("Folio1");
        var order = new List<OpenDocument> { ledger, folio };
        var tabs = new Tabs(order) { Active = ledger };
        var recovery = new DocumentRecovery([new Provider()], NullLogger<DocumentRecovery>.Instance, _directory, placement: tabs);
        await recovery.SnapshotAsync(ledger, ct);
        await recovery.SnapshotAsync(folio, ct);

        tabs.Active = folio;
        order.Reverse();
        await recovery.RefreshPlacementsAsync(ct);

        var pending = new DocumentRecovery([new Provider()], NullLogger<DocumentRecovery>.Instance, _directory).Pending;
        Assert.Equal(["Folio1", "Ledger1"], pending.Select(snapshot => snapshot.Title));
        Assert.True(pending[0].Active);
        Assert.False(pending[1].Active);
    }

    private static OpenDocument Document(string title) =>
        new(ModuleKind.Sheets, title, new Avalonia.Controls.Panel(), new UndoStack()) { Model = title };

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
