using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round352OutlineLevelTests
{
    private readonly OutlineLevelShift _shift = new();

    [Fact]
    public void Tab_demotes_the_caret_line_and_shift_tab_promotes_it_back()
    {
        const string text = "One\nbullet one\nThree";
        var (demoted, start, end) = _shift.Shift(text, 8, 8, demote: true);

        Assert.Equal("One\n\tbullet one\nThree", demoted);
        Assert.Equal((9, 9), (start, end));
        Assert.Equal(text, _shift.Shift(demoted, start, end, demote: false).Text);
    }

    [Fact]
    public void Tab_shifts_every_selected_line()
    {
        var (shifted, _, _) = _shift.Shift("A\nb\nc\nD", 2, 5, demote: true);

        Assert.Equal("A\n\tb\n\tc\nD", shifted);
    }
}
