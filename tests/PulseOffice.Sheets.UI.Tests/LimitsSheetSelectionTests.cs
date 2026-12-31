using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class LimitsSheetSelectionTests
{
    private readonly SheetSelection _selection = new();

    private static CellRange R(string text)
    {
        Assert.True(CellRange.TryParseA1(text, out var range));
        return range;
    }

    private static CellAddress A(string text) => R(text).Start;

    private string Shown => string.Join(' ', _selection.Areas);

    [Fact]
    public void Areas_are_added_extended_and_taken_away()
    {
        _selection.MoveTo(A("A1"));
        _selection.ExtendTo(A("B2"));
        _selection.AddFrom(A("D4"));
        _selection.ExtendTo(A("E5"));
        Assert.Equal("A1:B2 D4:E5", Shown);
        Assert.Equal(A("D4"), _selection.Active);

        _selection.TakeAway(_selection.Areas, R("D4"));
        Assert.Equal(7, _selection.DistinctAreas.Sum(area => area.CellCount));
        Assert.False(_selection.Contains(A("D4")));

        _selection.MoveTo(A("C3"));
        Assert.True(_selection.IsSingleCell);
    }

    [Fact]
    public void Taking_the_last_cell_away_keeps_it_selected()
    {
        _selection.MoveTo(A("C3"));
        _selection.TakeAway(_selection.Areas, R("C3"));
        Assert.Equal("C3", Shown);
    }

    [Fact]
    public void Tab_goes_through_every_area_and_back()
    {
        _selection.SelectAreas([R("A1:B1"), R("D4")]);
        var seen = new List<string>();
        for (var step = 0; step < 3; step++)
        {
            _selection.Advance(byRow: false, backwards: false);
            seen.Add(_selection.Active.ToA1());
        }
        _selection.Advance(byRow: false, backwards: true);

        Assert.Equal(["B1", "D4", "A1"], seen);
        Assert.Equal("D4", _selection.Active.ToA1());
    }

    [Fact]
    public void In_the_adding_mode_arrows_keep_what_is_selected()
    {
        _selection.MoveTo(A("A1"));
        _selection.SetAdding(true);
        _selection.Navigate(A("A2"));
        _selection.Navigate(A("A3"));
        _selection.ExtendTo(A("B3"));
        _selection.Navigate(A("D3"));
        Assert.Equal("A1 A3:B3 D3", Shown);

        _selection.SetAdding(false);
        _selection.Navigate(A("E3"));
        Assert.Equal("E3", Shown);
    }

    [Theory]
    [InlineData("A1:B2;D4", "A1:B2 D4")]
    [InlineData("A1:B2,D4", "A1:B2 D4")]
    [InlineData("Both", "A1 C3")]
    [InlineData("Both;E5", "A1 C3 E5")]
    [InlineData("A1;Sheet9!B2", "")]
    public void The_name_box_reads_lists_of_areas_and_names_of_unions(string typed, string areas)
    {
        var workbook = new Workbook();
        workbook.AddSheet("Data");
        workbook.DefineName(new DefinedName("Both", "Data.$A$1~Data.$C$3"));

        Assert.Equal(areas, string.Join(' ', new NameBoxResolver().Resolve(typed, workbook, 0)?.Areas ?? []));
    }
}
