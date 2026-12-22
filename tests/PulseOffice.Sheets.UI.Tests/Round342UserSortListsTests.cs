using PulseOffice.Sheets.UI.DataDialogs;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342UserSortListsTests
{
    [Fact]
    public void Lists_are_split_by_semicolons_and_items_by_commas()
    {
        var lists = new SortListText().Parse(" Nord, Sud, Est ; Basso,Medio,Alto;solo ");

        Assert.Equal(2, lists.Count);
        Assert.Equal(["Nord", "Sud", "Est"], lists[0]);
        Assert.Equal(["Basso", "Medio", "Alto"], lists[1]);
    }

    [Fact]
    public void No_text_gives_no_lists() => Assert.Empty(new SortListText().Parse(null));
}
