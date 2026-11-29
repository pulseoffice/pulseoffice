using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class MathRoundingNamesDirectTests
{
    private readonly XlsxFormulaSyntax _xlsx = new();

    [Theory]
    [InlineData("_xlfn.CEILING.MATH(4.3)", "=CEILING.MATH(4.3)")]
    [InlineData("_xlfn.FLOOR.MATH(4.7)", "=FLOOR.MATH(4.7)")]
    public void ExcelMathRoundingFunctionsKeepTheirNamesOnImport(string xlsx, string formula)
    {
        Assert.Equal(formula, _xlsx.ToInternal(xlsx));
        Assert.Equal(xlsx, _xlsx.ToOpenXml(formula));
    }
}
