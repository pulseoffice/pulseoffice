using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PulseOffice.UI.Controls.References;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class BatteryX11DropFocusTests
{
    private sealed class NoDialogs : IDialogService, IDialogCollapse
    {
        public bool IsDialogOpen => false;
        public bool IsCollapsed => false;
        public string? TopDialogTitle => null;

        public event EventHandler? CollapsedChanged
        {
            add { }
            remove { }
        }

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult<TResult?>(default);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }

        public IDisposable Collapse(Control bar, Action interrupted) => throw new NotSupportedException();
    }

    private static ShellWindowScope Scope()
    {
        var dialogs = new NoDialogs();
        return new ShellWindowScope(new DocumentWorkspace(), dialogs, dialogs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_drop_on_a_window_focuses_that_window_before_the_drop_is_handled(bool drop)
    {
        var first = Scope();
        var second = Scope();
        var focus = new ShellWindowFocus(first);
        focus.Enter(second);
        var target = new Panel();
        new ShellWindowWiring(null!, null!, null!, focus).FocusOnDrop(target, second);
        target.AddHandler(drop ? DragDrop.DropEvent : DragDrop.DragOverEvent, (_, e) => e.Handled = true, RoutingStrategies.Bubble);

        var routed = drop ? DragDrop.DropEvent : DragDrop.DragOverEvent;
        target.RaiseEvent(new DragEventArgs(routed, new DataTransfer(), target, new Point(1, 1), KeyModifiers.None));

        Assert.Same(second, focus.Current);
    }
}
