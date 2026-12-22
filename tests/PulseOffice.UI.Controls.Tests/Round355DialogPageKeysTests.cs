using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round355DialogPageKeysTests
{
    [Fact]
    public Task Control_page_down_and_control_tab_turn_the_pages_of_a_dialog() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new DialogHost();
        host.Use(new IconCatalog(), new TextCatalog(UiLanguage.English));
        var window = new Window { Width = 800, Height = 600, Content = host };
        window.Show();
        var strip = new PageTabStrip(["a", "b", "c"]);
        var field = new TextBox();
        _ = host.ShowAsync<object>(new StackPanel { Children = { strip, field } }, new DialogOptions { TitleKey = "cancel" });
        Dispatcher.UIThread.RunJobs();
        field.Focus();

        window.KeyPress(Key.PageDown, RawInputModifiers.Control, PhysicalKey.PageDown, null);
        Assert.Equal(1, strip.Selected);
        window.KeyPress(Key.Tab, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Tab, null);
        window.KeyPress(Key.Tab, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Tab, null);

        Assert.Equal(2, strip.Selected);
        host.Close(null);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
