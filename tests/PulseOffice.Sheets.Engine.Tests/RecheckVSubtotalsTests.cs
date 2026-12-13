using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class RecheckVSubtotalsTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private readonly SheetSubtotals _subtotals = new();
    private readonly SheetSnapshots _snapshots = new();

    private static CellAddress A(string text) => CellAddress.TryParseA1(text, out var address) ? address : throw new ArgumentException(text);

    private (Workbook Workbook, CalculationEngine Engine, Worksheet Sheet) Table(params string[] groups)
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(A("A1"), CellValue.Text("Name"));
        sheet.SetValue(A("B1"), CellValue.Text("Amount"));
        for (var row = 0; row < groups.Length; row++)
        {
            sheet.SetValue(new CellAddress(row + 1, 0), CellValue.Text(groups[row]));
            sheet.SetValue(new CellAddress(row + 1, 1), CellValue.Number(row + 1));
        }
        return (workbook, engine, sheet);
    }

    private static SubtotalRequest Request(int rows) =>
        new(new CellRange(A("A1"), new CellAddress(rows, 2)), GroupColumn: 0, ValueColumns: [1]) { Outline = true };

    [Fact]
    public void Undo_and_redo_restore_a_named_total_below_the_widened_name_with_iteration_on()
    {
        var (workbook, engine, sheet) = Table("a", "b", "c");
        workbook.Calculation = workbook.Calculation with { Iterative = true };
        workbook.DefineName(new DefinedName("Amounts", sheet.Name + ".$B$2:$B$4"));
        engine.SetFormula(new SheetCell(0, A("B6")), "=SUM(Amounts)");
        var names = workbook.DefinedNames.ToList();
        var before = _snapshots.Capture(sheet);

        _subtotals.Apply(engine, 0, Request(3));
        var after = _snapshots.Capture(sheet);
        var widened = workbook.DefinedNames.ToList();
        var total = sheet.GetValue(A("B10"));
        Assert.NotEqual(names, widened);
        Assert.NotEmpty(sheet.RowGroups);

        _snapshots.Restore(engine, 0, before);

        Assert.Equal(names, workbook.DefinedNames);
        Assert.Empty(sheet.RowGroups);
        Assert.Equal("=SUM(Amounts)", "=" + sheet[A("B6")].Formula!.TrimStart('='));
        Assert.Equal(6, sheet.GetValue(A("B6")).AsNumber());
        Assert.True(sheet[A("B7")].Value.IsEmpty);
        Assert.Empty(engine.CircularCells);

        _snapshots.Restore(engine, 0, after);

        Assert.Equal(widened, workbook.DefinedNames);
        Assert.Equal(after.RowGroups, sheet.RowGroups);
        Assert.Equal(6, sheet.GetValue(A("B8")).AsNumber());
        Assert.Equal(total, sheet.GetValue(A("B10")));
    }

    [Fact]
    public void Clearing_a_sheet_forgets_the_dependencies_of_its_formulas()
    {
        var (workbook, engine, sheet) = Table("a");
        workbook.Calculation = workbook.Calculation with { Iterative = true };
        engine.SetFormula(new SheetCell(0, A("D3")), "=D1");

        sheet.Clear();
        engine.SetFormula(new SheetCell(0, A("D1")), "=SUM(D2:D3)+1");

        Assert.Equal(1, sheet.GetValue(A("D1")).AsNumber());
        Assert.True(sheet[A("D3")].Value.IsEmpty);
    }

    [Theory]
    [InlineData("abc", "C2:C4", true)]
    [InlineData("aab", "C2:C3", false)]
    [InlineData("aab", "C3:C4", true)]
    [InlineData("aab", "C2:C2", false)]
    public void An_array_split_by_a_subtotal_row_is_reported(string groups, string area, bool splits)
    {
        var (workbook, engine, _) = Table([.. groups.Select(group => group.ToString())]);
        Assert.True(CellRange.TryParseA1(area, out var range));
        engine.SetArrayFormula(new SheetCell(0, range.Start), range, "=B2:B4*2");

        Assert.Equal(splits, _subtotals.SplitsArrays(workbook, 0, Request(groups.Length)));
    }

    [Fact]
    public void Replacing_subtotals_around_a_whole_array_is_allowed()
    {
        var (workbook, engine, _) = Table("a", "a", "b");
        engine.SetArrayFormula(new SheetCell(0, A("C2")), new CellRange(A("C2"), A("C3")), "=B2:B3*2");
        _subtotals.Apply(engine, 0, Request(3));
        var again = Request(6) with { ReplaceCurrent = true };

        Assert.False(_subtotals.SplitsArrays(workbook, 0, again));
        Assert.Equal(3, _subtotals.Apply(engine, 0, again).Removed);
    }
}
