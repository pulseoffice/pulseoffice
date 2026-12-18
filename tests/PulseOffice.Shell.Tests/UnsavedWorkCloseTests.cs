using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class UnsavedWorkCloseTests
{
    private sealed class NoDialogs : IDialogService
    {
        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) =>
            throw new InvalidOperationException("No document should be asked about.");

        public Task ShowAsync(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    private sealed class Work(bool answer) : IUnsavedWork
    {
        public int Asked { get; private set; }

        public bool HasUnsavedWork { get; set; } = true;

        public Task<bool> ResolveUnsavedWorkAsync()
        {
            Asked++;
            HasUnsavedWork = !answer;
            return Task.FromResult(answer);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Quitting_asks_about_unsaved_macro_code_before_the_documents(bool resolved)
    {
        var registry = new UnsavedWorkRegistry();
        var work = new Work(resolved);
        using var registration = registry.Register(work);
        var guard = new UnsavedChangesGuard(new DocumentWorkspace(), [], new NoDialogs(), new FakeTextCatalog(), registry);

        Assert.True(guard.HasUnsaved);
        Assert.Equal(resolved, await guard.ConfirmCloseAllAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, work.Asked);
    }

    [Fact]
    public void A_closed_editor_no_longer_counts()
    {
        var registry = new UnsavedWorkRegistry();
        registry.Register(new Work(true)).Dispose();

        Assert.Empty(registry.Pending);
    }
}
