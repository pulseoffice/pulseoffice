using PulseOffice.Sheets.UI.Dialogs;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round346TextToColumnsTests
{
    [Fact]
    public void The_separator_found_in_every_line_is_chosen_and_tab_is_the_default()
    {
        var comma = TextToColumnsChoice.ForSample(["red,001,1/2/2024", "blue,12,3/4/2024"]);
        var none = TextToColumnsChoice.ForSample(["plain"]);

        Assert.True(comma.Comma);
        Assert.False(comma.Semicolon);
        Assert.True(none.Tab);
        Assert.False(none.Semicolon);
    }
}
