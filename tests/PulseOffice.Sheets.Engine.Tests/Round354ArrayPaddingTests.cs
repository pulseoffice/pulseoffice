using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round354ArrayPaddingTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private CellValue Evaluate(string formula)
    {
        var (_, engine) = fixture.CreateWorkbook();
        var target = new SheetCell(0, new CellAddress(20, 5));
        engine.SetFormula(target, formula);
        return engine.GetValue(target);
    }

    [Fact]
    public void Arrays_of_different_sizes_take_the_larger_size_and_pad_with_not_available()
    {
        Assert.Equal(3, Evaluate("=ROWS(SEQUENCE(2)+SEQUENCE(3;2))").AsNumber());
        Assert.Equal(CellError.NotAvailable, Evaluate("=INDEX(SEQUENCE(2)+SEQUENCE(3;2);3;1)").Error);
        Assert.Equal(CellError.NotAvailable, Evaluate("=INDEX({1;2}+{1;2;3};1;3)").Error);
        Assert.Equal(6, Evaluate("=INDEX(SEQUENCE(2)+SEQUENCE(3;2);2;2)").AsNumber());
    }
}
