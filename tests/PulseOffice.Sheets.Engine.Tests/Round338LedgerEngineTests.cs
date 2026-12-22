using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round338LedgerEngineTests
{
    private readonly SheetAutoSum _autoSum = new();

    private static Worksheet Sheet(params (int Row, int Column)[] numbers)
    {
        var sheet = new Worksheet("S");
        foreach (var (row, column) in numbers) sheet.SetValue(new CellAddress(row, column), CellValue.Number(1));
        return sheet;
    }

    private static CellRange Range(string text) => CellRange.TryParseA1(text, out var range) ? range : throw new ArgumentException(text);

    [Fact]
    public void An_empty_last_row_receives_the_column_sums()
    {
        var plan = _autoSum.Plan(Sheet((0, 0), (1, 0), (2, 0), (3, 0)), Range("A1:A5"));

        var only = Assert.Single(plan);
        Assert.Equal(new CellAddress(4, 0), only.Target);
        Assert.Equal("=SUM(A1:A4)", only.Formula);
    }

    [Fact]
    public void A_single_row_is_summed_to_its_right()
    {
        var plan = _autoSum.Plan(Sheet((0, 0), (0, 1), (0, 2)), Range("A1:C1"));

        var only = Assert.Single(plan);
        Assert.Equal(new CellAddress(0, 3), only.Target);
        Assert.Equal("=SUM(A1:C1)", only.Formula);
    }

    [Fact]
    public void Empty_last_row_and_column_get_row_column_and_grand_totals()
    {
        var plan = _autoSum.Plan(Sheet((0, 0), (0, 1), (1, 0), (1, 1)), Range("A1:C3"));

        Assert.Equal(["=SUM(A1:A2)", "=SUM(B1:B2)", "=SUM(A1:B1)", "=SUM(A2:B2)", "=SUM(A3:B3)"], plan.Select(placement => placement.Formula));
        Assert.Equal(new CellAddress(2, 2), plan[^1].Target);
    }

    [Fact]
    public void Sums_below_a_block_skip_an_occupied_row()
    {
        var sheet = Sheet((0, 0), (1, 0));
        sheet.SetValue(new CellAddress(2, 0), CellValue.Text("note"));

        Assert.Equal(new CellAddress(3, 0), Assert.Single(_autoSum.Plan(sheet, Range("A1:A2"))).Target);
    }

    [Fact]
    public void Solver_names_keep_a_function_right_side_whole()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        var names = new[]
        {
            new DefinedName("solver_lhs1", "$A$1", sheet.Name),
            new DefinedName("solver_rel1", "1", sheet.Name),
            new DefinedName("solver_rhs1", "SUM($B$1,$B$2)", sheet.Name),
            new DefinedName("solver_num", "1", sheet.Name),
            new DefinedName("solver_adj", "($A$1,$A$2)", sheet.Name),
        };

        var model = new SolverNames().Read(workbook, 0, names);

        Assert.NotNull(model);
        Assert.Equal("SUM($B$1,$B$2)", Assert.Single(model.Constraints).Right!.Expression);
        Assert.Equal(2, model.Variables.Count);
    }
}
