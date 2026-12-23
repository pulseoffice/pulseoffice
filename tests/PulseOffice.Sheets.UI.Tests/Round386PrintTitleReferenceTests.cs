using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.PageLayout;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round386PrintTitleReferenceTests
{
    private readonly PrintTitleReferences _titles = new();

    [Fact]
    public void A_band_that_starts_below_the_first_row_shows_and_reads_back_its_real_rows()
    {
        Assert.Equal("$3:$4", _titles.Text(new PrintTitleBand(2, 2), StructureAxis.Rows));
        Assert.Equal(new PrintTitleBand(2, 2), _titles.Read("$3:$4", StructureAxis.Rows));
        Assert.Equal(new PrintTitleBand(2, 1), _titles.Read("3", StructureAxis.Rows));
        Assert.Equal(string.Empty, _titles.Text(new PrintTitleBand(0, 0), StructureAxis.Rows));
        Assert.Equal(new PrintTitleBand(0, 0), _titles.Read(" ", StructureAxis.Rows));
        Assert.Null(_titles.Read("A3", StructureAxis.Rows));
    }

    [Fact]
    public void Columns_read_letters_and_a_picked_range_gives_its_rows_or_columns()
    {
        Assert.Equal("$B:$C", _titles.Text(new PrintTitleBand(1, 2), StructureAxis.Columns));
        Assert.Equal(new PrintTitleBand(1, 2), _titles.Read("$b:$c", StructureAxis.Columns));
        Assert.Null(_titles.Read("1:2", StructureAxis.Columns));
        Assert.True(CellRange.TryParseA1("B3:D4", out var picked));
        Assert.Equal(new PrintTitleBand(2, 2), _titles.Of(picked, StructureAxis.Rows));
        Assert.Equal(new PrintTitleBand(1, 3), _titles.Of(picked, StructureAxis.Columns));
    }
}
