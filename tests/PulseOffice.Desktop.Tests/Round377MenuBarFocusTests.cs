using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Shell.Surfaces;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round377MenuBarFocusTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_menu_bar_item_passed_by_Tab_is_no_longer_selected() => headless.Session.Dispatch(() =>
    {
        var file = new MenuItem { Header = "File" };
        var menu = new CommandMenuBar { Items = { file, new MenuItem { Header = "Edit" } } };
        var next = new Button { Content = "New" };
        var window = new Window { Content = new StackPanel { Children = { menu, next } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        file.Focus(NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();
        Assert.True(file.IsSelected);

        next.Focus(NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();

        Assert.False(file.IsSelected);
        window.Close();
    }, CancellationToken.None);
}
