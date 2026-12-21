using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class SolverModelFollowTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private static SolverArea Area(string a1, string? sheet = null) => new(CellRange.TryParseA1(a1, out var range) ? range : default, sheet);

    [Fact]
    public void The_model_follows_inserted_rows_removed_rows_and_renamed_sheets()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var name = workbook.Sheets[0].Name;
        var other = workbook.AddSheet("Other");
        workbook.Sheets[0].Solver = new SolverModel
        {
            Objective = Area("B1"),
            Variables = [Area("A3:A4"), Area("A9")],
            Constraints = [new(Area("C9"), ConstraintOperator.LessOrEqual, SolverOperand.Of(5)), new(Area("C3"), ConstraintOperator.Equal, SolverOperand.Of(Area("D3")))],
        };
        other.Solver = new SolverModel { Objective = Area("A5", name), Variables = [Area("A5")] };

        new SheetStructure().InsertRows(engine, 0, 1, 2);
        Assert.Equal([Area("A5:A6"), Area("A11")], workbook.Sheets[0].Solver!.Variables);
        Assert.Equal(Area("A7", name), other.Solver!.Objective);
        Assert.Equal([Area("A5")], other.Solver.Variables);

        new SheetStructure().DeleteRows(engine, 0, 10, 1);
        Assert.Equal([Area("A5:A6")], workbook.Sheets[0].Solver!.Variables);
        Assert.Equal(Area("D5"), Assert.Single(workbook.Sheets[0].Solver!.Constraints).Right!.Area);

        var renaming = new SheetRenaming();
        var plan = renaming.Plan(workbook, workbook.Sheets[0], "Model");
        renaming.Apply(engine, plan);
        Assert.Equal("Model", other.Solver!.Objective!.Sheet);
        renaming.Revert(engine, plan);
        Assert.Equal(name, other.Solver!.Objective!.Sheet);
    }

    [Fact]
    public void Ranges_before_deleted_lines_keep_their_size()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        var sheet = workbook.Sheets[0];
        sheet.Validations.Add(new DataValidation { Range = Area("B2:C3").Range, Kind = ValidationKind.WholeNumber });
        sheet.PrintRanges.Add(Area("B2:C3").Range);

        new SheetStructure().DeleteRows(engine, 0, 20, 2);
        new SheetStructure().DeleteColumns(engine, 0, 9, 1);

        Assert.Equal(Area("B2:C3").Range, Assert.Single(sheet.Validations).Range);
        Assert.Equal(Area("B2:C3").Range, Assert.Single(sheet.PrintRanges));
    }
}
