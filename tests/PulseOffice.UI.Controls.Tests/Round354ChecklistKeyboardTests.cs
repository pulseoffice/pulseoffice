using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Lists;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round354ChecklistKeyboardTests
{
    [Fact]
    public Task Space_on_the_focused_row_toggles_its_check() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var control = new ChecklistControl(new ChecklistModel(["A", "B", "C"], ["A", "B", "C"]), new TextCatalog(UiLanguage.Italian));
        var window = new Window { Width = 300, Height = 300, Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var list = control.GetVisualDescendants().OfType<ListBox>().Single();
        list.SelectedIndex = 1;
        list.ContainerFromIndex(1)!.Focus();
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["A", "C"], control.Model.Checked);
        Assert.False(list.ContainerFromIndex(1)!.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Space_on_the_check_box_of_a_row_toggles_it_once() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var control = new ChecklistControl(new ChecklistModel(["A", "B"], []), new TextCatalog(UiLanguage.Italian));
        var window = new Window { Width = 300, Height = 300, Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        control.GetVisualDescendants().OfType<CheckBox>().First().Focus();

        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

        Assert.Equal(["A"], control.Model.Checked);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
