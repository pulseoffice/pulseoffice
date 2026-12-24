using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round399TableResizeTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private readonly TableResize _tables = new();

    private (Recalculation.CalculationEngine Engine, Workbook Workbook, Worksheet Sheet) Table()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Qty"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Double"));
        for (var row = 1; row <= 3; row++)
        {
            engine.SetValue(new SheetCell(0, new CellAddress(row, 0)), CellValue.Number(row));
            engine.SetFormula(new SheetCell(0, new CellAddress(row, 1)), $"A{row + 1}*2");
            sheet.SetStyle(new CellAddress(row, 0), row);
        }
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "T", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(3, 1)) });
        return (engine, workbook, sheet);
    }

    [Fact]
    public void A_row_typed_below_grows_the_table_with_its_banding_and_calculated_column()
    {
        var (engine, workbook, sheet) = Table();
        engine.SetValue(new SheetCell(0, new CellAddress(4, 0)), CellValue.Number(10));

        var grown = Assert.IsType<DatabaseRange>(_tables.GrownBy(workbook, 0, new CellAddress(4, 0)));
        _tables.Resize(engine, workbook.DatabaseRanges.Find("T")!, grown.Range, column => "Column" + column);
        engine.RecalculateAll();

        Assert.Equal(new CellRange(CellAddress.First, new CellAddress(4, 1)), workbook.DatabaseRanges.Find("T")!.Range);
        Assert.Equal(2, sheet.OwnStyleAt(new CellAddress(4, 0)));
        Assert.Equal(20, engine.GetValue(new SheetCell(0, new CellAddress(4, 1))).AsNumber());
    }

    [Fact]
    public void A_column_typed_to_the_right_grows_the_table_and_names_its_header()
    {
        var (engine, workbook, sheet) = Table();

        var grown = Assert.IsType<DatabaseRange>(_tables.GrownBy(workbook, 0, new CellAddress(2, 2)));
        _tables.Resize(engine, workbook.DatabaseRanges.Find("T")!, grown.Range, column => "Column" + column);

        Assert.Equal(new CellAddress(3, 2), workbook.DatabaseRanges.Find("T")!.Range.End);
        Assert.Equal("Column3", sheet.GetValue(new CellAddress(0, 2)).AsText());
    }

    [Fact]
    public void Typing_elsewhere_or_over_another_table_does_not_grow_it()
    {
        var (_, workbook, _) = Table();
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "Other", SheetIndex = 0, Range = new CellRange(new CellAddress(4, 0), new CellAddress(6, 1)) });

        Assert.Null(_tables.GrownBy(workbook, 0, new CellAddress(4, 0)));
        Assert.Null(_tables.GrownBy(workbook, 0, new CellAddress(8, 0)));
    }
}
