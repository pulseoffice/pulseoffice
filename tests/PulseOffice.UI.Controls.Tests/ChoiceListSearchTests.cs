using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.UI.Controls.Lists;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ChoiceListSearchTests
{
    [Fact]
    public void Matches_at_the_start_come_before_matches_inside_and_case_is_ignored() =>
        Assert.Equal(["Apple", "Pineapple", "Grape"],
            new ContainsChoiceListFilter().Filter(["Pineapple", "Banana", "Apple", "Grape"], "ap"));

    [Fact]
    public void An_empty_query_keeps_every_choice()
    {
        IReadOnlyList<string> choices = ["b", "a"];
        Assert.Same(choices, new ContainsChoiceListFilter().Filter(choices, "  "));
    }

    [Fact]
    public Task Typing_filters_and_arrows_and_Enter_choose_among_the_filtered() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 200, Height = 100 };
        var window = new Window { Content = host };
        window.Show();
        var popup = new ChoiceListPopup(new ContainsChoiceListFilter(), "Search");
        string? chosen = null;

        popup.Show(host, new Rect(0, 0, 80, 20), ["North", "South", "East", "Southwest"], null, value => chosen = value);
        popup.SearchBox!.Text = "south";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Equal(["South", "Southwest"], popup.Shown);
        Assert.True(popup.HandleKey(Key.Down));
        Assert.True(popup.HandleKey(Key.Enter));
        Assert.Equal("Southwest", chosen);
        Assert.False(popup.IsOpen);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Without_a_filter_there_is_no_search_box() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border();
        var window = new Window { Content = host };
        window.Show();
        var popup = new ChoiceListPopup();

        popup.Show(host, new Rect(0, 0, 80, 20), ["a"], null, _ => { });

        Assert.Null(popup.SearchBox);
        popup.Close();
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_field_without_choices_is_typed_in_place_and_can_be_emptied() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 300, Height = 200 };
        var window = new Window { Content = host };
        window.Show();
        var popup = new ChoiceListPopup(new ContainsChoiceListFilter(), "Search", acceptsTyped: true);
        string? chosen = null;

        popup.Show(host, new Rect(20, 60, 180, 30), [], null, value => chosen = value);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var box = popup.SearchBox!;
        var field = host.PointToScreen(new Point(20, 60));
        var typed = box.PointToScreen(default);

        Assert.InRange(typed.Y - field.Y, 0, 8);
        Assert.True(box.Bounds.Height >= 30, $"{box.Bounds}");
        box.Text = string.Empty;
        Assert.True(popup.HandleKey(Key.Enter));
        Assert.Equal(string.Empty, chosen);
        window.Close();
    }, TestContext.Current.CancellationToken);
}
