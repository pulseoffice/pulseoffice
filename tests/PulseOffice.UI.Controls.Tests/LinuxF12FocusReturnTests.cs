using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class LinuxF12FocusReturnTests
{
    private readonly ITextCatalog _texts = new TextCatalog(UiLanguage.English);

    [Fact]
    public Task Escape_closes_the_side_panel_and_gives_focus_back() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var document = new TextBox();
        var panel = new SidePanelView(_texts);
        var field = new TextBox();
        panel.Register(new SidePanelPage("find", () => field));
        var window = new Window { Width = 600, Height = 300, Content = new DockPanel { Children = { panel, document } } };
        DockPanel.SetDock(panel, Dock.Right);
        window.Show();
        document.Focus();

        panel.Show("find");
        Dispatcher.UIThread.RunJobs();
        field.Focus();
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(panel.IsOpen);
        Assert.True(document.IsFocused);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Accepting_a_status_field_gives_focus_back() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var time = new ManualTime();
        var status = new StatusBarService(time, new NotificationCenter(time), new NotificationHistory(time));
        var bar = new StatusBarView(status);
        var segment = status.Register("page", StatusSegmentKind.Contextual);
        segment.Text = "1";
        segment.Accept = _ => true;
        var document = new TextBox();
        var window = new Window { Width = 600, Height = 200, Content = new DockPanel { Children = { bar, document } } };
        DockPanel.SetDock(bar, Dock.Bottom);
        window.Show();
        document.Focus();

        segment.RequestFocus();
        Dispatcher.UIThread.RunJobs();
        Assert.True(bar.InputOf("page")!.IsFocused);
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(document.IsFocused);
        window.Close();
    }, CancellationToken.None);
}
