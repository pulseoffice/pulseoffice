using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round350InferredFormatTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_formula_takes_the_format_of_its_operands_only_where_the_workbook_infers_formats(bool infers)
    {
        var (workbook, engine) = fixture.CreateWorkbook();
        workbook.Calculation = workbook.Calculation with { InfersFormulaFormats = infers };
        var sheet = workbook.Sheets[0];
        sheet.SetStyle(new CellAddress(0, 1), workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = 10 }));
        engine.SetValue(new SheetCell(0, new CellAddress(0, 1)), CellValue.Number(10));
        engine.SetFormula(new SheetCell(0, CellAddress.First), "=B1+1");

        Assert.Equal(infers, sheet[CellAddress.First].InferredFormatId != 0);
    }
}
