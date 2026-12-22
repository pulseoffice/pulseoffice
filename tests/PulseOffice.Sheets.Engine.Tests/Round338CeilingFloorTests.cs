using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round338CeilingFloorTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private readonly FormulaLocalization _localization = new(new FormulaParser(), new FunctionNameVocabulary());

    [Theory]
    [InlineData("=CEILING(-2.5,2)", "=CEILING.XCL(-2.5;2)")]
    [InlineData("=FLOOR(-2.5,2)", "=FLOOR.XCL(-2.5;2)")]
    [InlineData("=CEILING.ODF(-2.5,2)", "=CEILING(-2.5;2)")]
    [InlineData("=FLOOR.ODF(-2.5,2)", "=FLOOR(-2.5;2)")]
    [InlineData("=CEILING.XCL(1,2)", "=CEILING.XCL(1;2)")]
    public void English_names_take_the_excel_meaning(string typed, string canonical) =>
        Assert.Equal(canonical, _localization.ToCanonical(typed, "en"));

    [Theory]
    [InlineData("=CEILING.XCL(-2.5;2)", "=CEILING(-2.5,2)")]
    [InlineData("=FLOOR.XCL(-2.5;2)", "=FLOOR(-2.5,2)")]
    [InlineData("=CEILING(-2.5;2)", "=CEILING.ODF(-2.5,2)")]
    [InlineData("=FLOOR(-2.5;2)", "=FLOOR.ODF(-2.5,2)")]
    public void English_display_shows_excel_names(string canonical, string shown) =>
        Assert.Equal(shown, _localization.ToDisplay(canonical, "en"));

    [Fact]
    public void Italian_keeps_its_names() =>
        Assert.Equal("=CEILING(-2.5;2)", _localization.ToCanonical("=ARROTONDA.ECCESSO(-2,5;2)", "it"));

    [Theory]
    [InlineData("=CEILING(-2.5,2)", -2)]
    [InlineData("=FLOOR(-2.5,2)", -4)]
    public void Typed_english_formulas_compute_as_excel(string typed, double expected)
    {
        var (_, engine) = fixture.CreateWorkbook();
        var cell = new SheetCell(0, new CellAddress(0, 0));
        engine.SetFormula(cell, _localization.ToCanonical(typed, "en"));
        Assert.Equal(CellValue.Number(expected), engine.GetValue(cell));
    }

    [Fact]
    public void One_argument_ceiling_is_refused_in_english()
    {
        var (_, engine) = fixture.CreateWorkbook();
        var cell = new SheetCell(0, new CellAddress(0, 0));
        engine.SetFormula(cell, _localization.ToCanonical("=CEILING(2.5)", "en"));
        Assert.True(engine.GetValue(cell).IsError);
    }
}
