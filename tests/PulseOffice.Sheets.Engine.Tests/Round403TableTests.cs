using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round403TableTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private readonly TableResize _tables = new();
    private readonly TableTotals _totals = new(new TableTotalFunctions());

    private (Recalculation.CalculationEngine Engine, Workbook Workbook, Worksheet Sheet) Table()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Vendite"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Costi"));
        sheet.SetValue(new CellAddress(0, 2), CellValue.Text("Margine"));
        for (var row = 1; row <= 3; row++)
        {
            engine.SetValue(new SheetCell(0, new CellAddress(row, 0)), CellValue.Number(row * 10));
            engine.SetValue(new SheetCell(0, new CellAddress(row, 1)), CellValue.Number(row));
        }
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "T", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(3, 2)) });
        return (engine, workbook, sheet);
    }

    [Fact]
    public void A_formula_in_an_empty_table_column_becomes_its_calculated_formula_and_fills_the_body()
    {
        var (engine, workbook, _) = Table();
        engine.SetFormula(new SheetCell(0, new CellAddress(2, 2)), "=A3-B3");

        var calculated = Assert.IsType<DatabaseRange>(_tables.CalculatedBy(workbook, 0, new CellAddress(2, 2)));
        _tables.FillCalculatedColumn(engine, calculated, 2);
        engine.RecalculateAll();

        Assert.Equal("=A2-B2", workbook.DatabaseRanges.Find("T")!.CalculatedFormula(2));
        Assert.Equal(9, engine.GetValue(new SheetCell(0, new CellAddress(1, 2))).AsNumber());
        Assert.Equal(27, engine.GetValue(new SheetCell(0, new CellAddress(3, 2))).AsNumber());
    }

    [Fact]
    public void A_formula_beside_other_values_in_the_column_is_not_taken_as_calculated()
    {
        var (engine, workbook, _) = Table();
        engine.SetValue(new SheetCell(0, new CellAddress(1, 2)), CellValue.Number(5));
        engine.SetFormula(new SheetCell(0, new CellAddress(2, 2)), "=A3-B3");

        Assert.Null(_tables.CalculatedBy(workbook, 0, new CellAddress(2, 2)));
    }

    [Fact]
    public void A_row_added_below_takes_the_calculated_formula()
    {
        var (engine, workbook, _) = Table();
        workbook.DatabaseRanges.Define(workbook.DatabaseRanges.Find("T")!.WithCalculated(2, "=A2-B2"));
        engine.SetValue(new SheetCell(0, new CellAddress(4, 0)), CellValue.Number(50));

        var grown = Assert.IsType<DatabaseRange>(_tables.GrownBy(workbook, 0, new CellAddress(4, 0)));
        _tables.Resize(engine, workbook.DatabaseRanges.Find("T")!, grown.Range, column => "C" + column);
        engine.RecalculateAll();

        Assert.Equal(50, engine.GetValue(new SheetCell(0, new CellAddress(4, 2))).AsNumber());
    }

    [Fact]
    public void A_totals_row_is_appended_with_subtotals_and_removed_again()
    {
        var (engine, workbook, sheet) = Table();
        var table = workbook.DatabaseRanges.Find("T")!;

        var totalled = Assert.IsType<DatabaseRange>(_totals.Add(engine, table, "Totale"));
        engine.RecalculateAll();

        Assert.True(totalled.HasTotalsRow);
        Assert.Equal(4, totalled.Range.End.Row);
        Assert.Equal("Totale", sheet.GetValue(new CellAddress(4, 0)).AsText());
        Assert.Equal(6, engine.GetValue(new SheetCell(0, new CellAddress(4, 1))).AsNumber());

        var plain = _totals.Remove(engine, workbook.DatabaseRanges.Find("T")!);
        Assert.False(plain.HasTotalsRow);
        Assert.Equal(3, plain.Range.End.Row);
        Assert.True(sheet.GetValue(new CellAddress(4, 0)).IsEmpty);
    }

    [Fact]
    public void A_totals_row_is_refused_when_the_row_below_holds_data()
    {
        var (engine, workbook, _) = Table();
        engine.SetValue(new SheetCell(0, new CellAddress(4, 1)), CellValue.Number(1));

        Assert.Null(_totals.Add(engine, workbook.DatabaseRanges.Find("T")!, "Totale"));
    }
}
