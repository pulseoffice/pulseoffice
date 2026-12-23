using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round379AutosaveReleaseTests
{
    private sealed class OpenSet : IWorkspaceSet
    {
        public List<OpenDocument> Open { get; } = [];

        public IReadOnlyList<IDocumentWorkspace> Workspaces => [];

        public IEnumerable<OpenDocument> Documents => Open;

        public IDocumentWorkspace? WorkspaceOf(OpenDocument document) => null;

        public void Add(IDocumentWorkspace workspace)
        {
        }

        public void Remove(IDocumentWorkspace workspace)
        {
        }

        public event EventHandler? Changed { add { } remove { } }
    }

    private sealed class NoRecovery : IDocumentRecovery
    {
        public IReadOnlyList<RecoverySnapshot> Pending => [];

        public Task SnapshotAsync(OpenDocument document, CancellationToken ct = default) => Task.CompletedTask;

        public Task WhenIdleAsync() => Task.CompletedTask;

        public Task<OpenDocument?> RestoreAsync(RecoverySnapshot snapshot, CancellationToken ct = default) =>
            Task.FromResult<OpenDocument?>(null);

        public void Discard(string id)
        {
        }

        public void DiscardFor(OpenDocument document)
        {
        }

        public void DiscardAll()
        {
        }

        public void DiscardSession()
        {
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenBothAndCloseFirst(OpenSet set, AutosaveCoordinator autosave, ModuleKind module)
    {
        var closing = new OpenDocument(module, "a", new Avalonia.Controls.Border(), new UndoStack());
        closing.History.Changed += (_, _) => GC.KeepAlive(closing);
        set.Open.Add(closing);
        set.Open.Add(new OpenDocument(module, "b", new Avalonia.Controls.Border(), new UndoStack()));
        autosave.TickAsync().GetAwaiter().GetResult();
        set.Open.Remove(closing);
        autosave.TickAsync().GetAwaiter().GetResult();
        return new WeakReference(closing);
    }

    [Theory]
    [InlineData(ModuleKind.Documents)]
    [InlineData(ModuleKind.Sheets)]
    [InlineData(ModuleKind.Presentations)]
    public void A_closed_document_is_released_while_another_stays_watched(ModuleKind module)
    {
        var set = new OpenSet();
        var settings = new SettingsService(
            [new ShellSettings()], [new InMemorySettingsStore(SettingScope.User)],
            new TextCatalog(UiLanguage.English), NullLogger<SettingsService>.Instance);
        using var autosave = new AutosaveCoordinator(
            set, new NoRecovery(), settings, new RecoverySchedule(), TimeProvider.System, NullLogger<AutosaveCoordinator>.Instance);

        var closed = OpenBothAndCloseFirst(set, autosave, module);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(closed.IsAlive);
        Assert.Single(set.Open);
    }
}
