using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round354TabbedDialogKeysTests
{
    [Fact]
    public Task Ctrl_Tab_and_Ctrl_PageUp_move_between_tabs() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var first = new TextBox();
        var view = new TabbedDialogView(
            [new DialogTab("A", () => first), new DialogTab("B", () => new TextBox()), new DialogTab("C", () => new TextBox())],
            () => null, new TextCatalog(UiLanguage.English));
        var host = new DialogHost();
        host.Use(new PulseOffice.UI.Icons.IconCatalog(), new TextCatalog(UiLanguage.English));
        var window = new Window { Width = 600, Height = 400, Content = host };
        window.Show();
        _ = host.ShowAsync<object>(view, new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = "prompt.confirm" });
        Dispatcher.UIThread.RunJobs();
        first.Focus();

        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Control);
        Assert.Equal(1, view.CurrentTab);
        window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.Control);
        Assert.Equal(2, view.CurrentTab);
        window.KeyPressQwerty(PhysicalKey.PageUp, RawInputModifiers.Control);
        Assert.Equal(1, view.CurrentTab);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
