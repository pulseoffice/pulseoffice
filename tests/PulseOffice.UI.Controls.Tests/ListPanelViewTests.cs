using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ListPanelViewTests
{
    private static (ListPanel Panel, ListPanelModelTests.Source Source, Window Window) Shown()
    {
        var source = new ListPanelModelTests.Source();
        var panel = new ListPanel(source, new IconCatalog(), new TextCatalog(UiLanguage.English));
        var window = new Window { Width = 300, Height = 500, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (panel, source, window);
    }

    [Fact]
    public Task Search_filters_the_list_and_Enter_goes_to_the_selected_row() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (panel, source, window) = Shown();

        panel.Search.Text = "bet";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, panel.List.ItemCount);
        panel.List.SelectedIndex = 0;
        panel.List.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        Assert.Equal(["Beta"], source.Visited);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task An_undo_refreshes_the_shown_rows_on_the_next_idle_turn() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var (panel, source, window) = Shown();
        panel.List.SelectedIndex = 1;

        Assert.True(await panel.Act(ListPanelActions.Delete));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, panel.List.ItemCount);
        source.History!.Undo();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, panel.List.ItemCount);
        window.Close();
    }, CancellationToken.None);
}
