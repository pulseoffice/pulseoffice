using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round413PresenterScreenTests
{
    private readonly ShowScreenChoice _choice = new();

    [Fact]
    public void Automatic_with_two_screens_puts_the_show_on_the_other_screen_and_the_console_on_the_app_screen()
    {
        Assert.Equal(new ShowScreenAssignment(1, 0), _choice.Choose([true, false], home: 0, chosen: -1, withPresenter: true));
        Assert.Equal(new ShowScreenAssignment(0, 1), _choice.Choose([true, false], home: 1, chosen: -1, withPresenter: true));
    }

    [Fact]
    public void A_chosen_show_screen_sends_the_console_to_another_screen()
    {
        Assert.Equal(new ShowScreenAssignment(0, 1), _choice.Choose([false, true], home: 0, chosen: 0, withPresenter: true));
        Assert.Equal(new ShowScreenAssignment(2, 0), _choice.Choose([true, false, false], home: 0, chosen: 2, withPresenter: true));
    }

    [Fact]
    public void One_screen_or_no_presenter_keeps_the_chosen_screen_only()
    {
        Assert.Equal(new ShowScreenAssignment(null, null), _choice.Choose([true], home: 0, chosen: -1, withPresenter: true));
        Assert.Equal(new ShowScreenAssignment(1, null), _choice.Choose([true, false], home: 0, chosen: 1, withPresenter: false));
    }

    [Fact]
    public void A_show_without_console_starts_on_the_screen_of_the_editor()
    {
        Assert.Equal(new ShowScreenAssignment(1, null), _choice.Choose([true, false], home: 1, chosen: -1, withPresenter: false));
        Assert.Equal(new ShowScreenAssignment(0, null), _choice.Choose([true, false], home: 0, chosen: 5, withPresenter: false));
        Assert.Equal(new ShowScreenAssignment(null, null), _choice.Choose([true, false], home: -1, chosen: -1, withPresenter: false));
    }
}
