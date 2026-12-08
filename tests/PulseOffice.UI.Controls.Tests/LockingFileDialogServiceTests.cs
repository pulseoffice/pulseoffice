using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class LockingFileDialogServiceTests
{
    private sealed class PendingDialogs : IFileDialogService
    {
        public TaskCompletionSource<ChosenFile?> Pending { get; } = new();

        public int Opened { get; private set; }

        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
        {
            Opened++;
            return Pending.Task;
        }

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
        {
            Opened++;
            return Pending.Task;
        }
    }

    [Fact]
    public async Task An_open_picker_locks_the_interface_and_refuses_a_second_picker()
    {
        var inner = new PendingDialogs();
        var interfaceLock = new InterfaceLock();
        var dialogs = new LockingFileDialogService(inner, interfaceLock);

        var first = dialogs.SaveFileAsync("Save", "name", [], TestContext.Current.CancellationToken);
        Assert.True(interfaceLock.IsLocked);

        Assert.Null(await dialogs.OpenFileAsync("Open", [], TestContext.Current.CancellationToken));
        Assert.Equal(1, inner.Opened);

        inner.Pending.SetResult(null);
        await first;
        Assert.False(interfaceLock.IsLocked);
    }
}
