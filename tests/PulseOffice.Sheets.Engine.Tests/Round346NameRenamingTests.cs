using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round346NameRenamingTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Formulas_follow_a_renamed_name_and_come_back_on_undo()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        workbook.Sheets[0].SetValue(new CellAddress(0, 1), CellValue.Number(2));
        workbook.Sheets[0].SetValue(new CellAddress(1, 1), CellValue.Number(3));
        var before = new DefinedName("Qty", $"{workbook.Sheets[0].Name}.$B$1:$B$2");
        workbook.DefineName(before);
        var target = new SheetCell(0, new CellAddress(0, 5));
        engine.SetFormula(target, "=SUM(Qty)+1");
        Assert.Equal(6, engine.GetValue(target).AsNumber());
        var after = before with { Name = "Quantity" };
        var renaming = new DefinedNameRenaming();

        renaming.Replace(engine, before, after);

        Assert.Equal("=SUM(Quantity)+1", workbook.Sheets[0][target.Address].Formula);
        Assert.Equal(6, engine.GetValue(target).AsNumber());

        renaming.Replace(engine, after, before);

        Assert.Equal("=SUM(Qty)+1", workbook.Sheets[0][target.Address].Formula);
    }
}
