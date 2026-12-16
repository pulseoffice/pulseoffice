using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ToolTipDismissalTests
{
    private sealed class Panel : ISidePanelHost
    {
        public bool IsOpen => false;

        public IReadOnlyList<string> Pages => [];

        public event EventHandler? Changed;

        public void Register(SidePanelPage page) { }

        public void Unregister(string key) { }

        public void Show(string key) => Changed?.Invoke(this, EventArgs.Empty);

        public void Toggle() { }

        public void Close() { }
    }

    private static (Window Window, Button Button, Panel Panel) Open()
    {
        var button = new Button { Content = "x" };
        ToolTip.SetTip(button, "tip");
        var window = new Window { Content = button, Width = 200, Height = 100 };
        var panel = new Panel();
        new ToolTipDismissal().Attach(window, panel);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        ToolTip.SetIsOpen(button, true);
        return (window, button, panel);
    }

    [Fact]
    public Task A_side_panel_change_closes_the_open_tooltip() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (window, button, panel) = Open();

        panel.Show("any");

        Assert.False(ToolTip.GetIsOpen(button));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Closing_the_window_closes_the_open_tooltip() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (window, button, _) = Open();

        window.Close();

        Assert.False(ToolTip.GetIsOpen(button));
    }, CancellationToken.None);
}
