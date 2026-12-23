using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round390ScenarioAreasTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private static readonly CellAddress J1 = new(0, 9);
    private static readonly CellAddress J2 = new(1, 9);
    private static readonly CellAddress L4 = new(3, 11);
    private static readonly CellAddress L5 = new(4, 11);

    [Fact]
    public void Showing_a_scenario_changes_only_its_cells_and_keeps_the_rest_of_their_bounding_box()
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        engine.SetFormula(new SheetCell(0, J2), "=J1*10");
        engine.SetValue(new SheetCell(0, L4), CellValue.Number(4));
        var scenario = new Scenario
        {
            Name = "Two",
            Range = new CellRange(J1, L5),
            Areas = [new CellRange(J1, J1), new CellRange(L5, L5)],
            Values = new Dictionary<CellAddress, CellValue> { [J1] = CellValue.Number(5), [L5] = CellValue.Number(9) },
        };

        new ScenarioManager().Apply(engine, 0, scenario);

        var sheet = workbook.Sheets[0];
        Assert.Equal("=J1*10", sheet[J2].Formula);
        Assert.Equal(50, sheet[J2].Value.AsNumber());
        Assert.Equal(4, sheet[L4].Value.AsNumber());
        Assert.Equal(9, sheet[L5].Value.AsNumber());
    }

    [Fact]
    public void Capturing_areas_keeps_them_and_updating_does_not_widen_them()
    {
        var (_, engine) = fixture.CreateWorkbook();
        engine.SetValue(new SheetCell(0, J1), CellValue.Number(1));
        engine.SetValue(new SheetCell(0, L5), CellValue.Number(2));

        var scenario = new ScenarioManager().Capture(engine, 0, [new CellRange(J1, J1), new CellRange(L5, L5)], "Two");

        Assert.Equal(2, scenario.Areas.Count);
        Assert.Equal(new CellRange(J1, L5), scenario.Range);
        Assert.Equal([J1, L5], scenario.Addresses.Order());
        Assert.Equal("J1;L5", scenario.AreasText);
    }
}
