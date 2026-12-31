using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class LedgerSelectionKindsTests
{
    private readonly LedgerSelectionKinds _kinds = new(new ObjectSelectionKinds());

    private static Workbook BookWithTable()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Data");
        workbook.DatabaseRanges.Define(new DatabaseRange
        {
            Name = "Sales",
            SheetIndex = 0,
            Range = new CellRange(new CellAddress(0, 0), new CellAddress(4, 2)),
        });
        return workbook;
    }

    [Fact]
    public void A_cell_inside_a_table_adds_the_table_kind()
    {
        var workbook = BookWithTable();

        var inside = _kinds.Of(workbook, 0, [new CellRange(new CellAddress(1, 1), new CellAddress(1, 1))], null);
        var outside = _kinds.Of(workbook, 0, [new CellRange(new CellAddress(9, 9), new CellAddress(9, 9))], null);

        Assert.Equal(SelectionKind.Cell | SelectionKind.Table, inside);
        Assert.Equal(SelectionKind.Cell, outside);
    }

    [Fact]
    public void A_selected_shape_adds_the_shape_kind()
    {
        var placed = new PlacedObject
        {
            Id = "s",
            Content = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle },
            Anchor = new CellAddress(2, 2),
            Size = new DocumentSize(Twip.FromPoints(120), Twip.FromPoints(80)),
        };

        var kind = _kinds.Of(BookWithTable(), 0, [new CellRange(new CellAddress(1, 1), new CellAddress(1, 1))], placed);

        Assert.Equal(SelectionKind.Cell | SelectionKind.Shape, kind);
    }
}
