using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round389RecoveryOrderTests : IDisposable
{
    private readonly string _directory = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-r389-" + Guid.NewGuid().ToString("N"));

    private sealed class Provider : IDocumentSnapshotProvider
    {
        public ModuleKind Module => ModuleKind.Sheets;

        public IRecoveryCapture Capture(OpenDocument document) => new DelegateCapture(document.Model, async (_, destination, ct) => await destination.WriteAsync(new byte[] { 1 }, ct));

        public Task<OpenDocument?> RestoreAsync(Stream source, string title, CancellationToken ct = default) => Task.FromResult<OpenDocument?>(null);
    }

    private sealed class Tabs(params OpenDocument[] order) : IRecoveryPlacement
    {
        public RecoveryPlace? PlaceOf(OpenDocument document) => new(Array.IndexOf(order, document), ReferenceEquals(order[0], document));
    }

    [Fact]
    public async Task Pending_snapshots_come_back_in_tab_order_with_the_active_one_marked()
    {
        var first = Document("Ledger1");
        var second = Document("Folio1");
        var recovery = new DocumentRecovery([new Provider()], NullLogger<DocumentRecovery>.Instance, _directory, placement: new Tabs(first, second));
        await recovery.SnapshotAsync(second, TestContext.Current.CancellationToken);
        await recovery.SnapshotAsync(first, TestContext.Current.CancellationToken);

        var pending = new DocumentRecovery([new Provider()], NullLogger<DocumentRecovery>.Instance, _directory).Pending;

        Assert.Equal(["Ledger1", "Folio1"], pending.Select(snapshot => snapshot.Title));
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
