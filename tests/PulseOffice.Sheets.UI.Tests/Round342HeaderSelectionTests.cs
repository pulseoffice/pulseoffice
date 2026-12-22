using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342HeaderSelectionTests
{
    [Fact]
    public void Extending_a_row_selection_keeps_whole_rows_from_the_anchor()
    {
        var selection = new SheetSelection();
        selection.SelectRow(4);
        selection.ExtendToRow(6);

        Assert.Equal(new CellRange(new CellAddress(4, 0), new CellAddress(6, CellAddress.MaxColumns - 1)), selection.Range);
    }

    [Fact]
    public void Extending_a_column_selection_upwards_keeps_whole_columns()
    {
        var selection = new SheetSelection();
        selection.SelectColumn(5);
        selection.ExtendToColumn(2);

        Assert.Equal(new CellRange(new CellAddress(0, 2), new CellAddress(CellAddress.MaxRows - 1, 5)), selection.Range);
    }
}
