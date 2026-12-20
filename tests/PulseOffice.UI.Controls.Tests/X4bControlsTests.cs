using PulseOffice.Testing;
using Avalonia.Controls;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class X4bControlsTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private sealed class PendingEditor : Border, IUnsavedWork
    {
        public bool HasUnsavedWork => true;

        public Task<bool> ResolveUnsavedWorkAsync() => Task.FromResult(true);
    }

    [Fact]
    public Task Closing_one_window_resolves_only_the_editors_shown_in_it() => Session.Dispatch(() =>
    {
        var registry = new UnsavedWorkRegistry();
        var mine = new PendingEditor();
        var other = new PendingEditor();
        var first = new Window { Content = mine };
        var second = new Window { Content = other };
        first.Show();
        second.Show();
        using var a = registry.Register(mine);
        using var b = registry.Register(other);

        Assert.Same(mine, Assert.Single(registry.PendingIn(first)));
        Assert.Same(other, Assert.Single(registry.PendingIn(second)));
        first.Close();
        second.Close();
    }, TestContext.Current.CancellationToken);
}
