using Xunit;

namespace PulseOffice.Formulas.Tests;

public sealed class Round359FormulaLimitTests
{
    private readonly FormulaParser _parser = new();

    [Fact]
    public void Lim_from_takes_its_argument_as_the_limit_under_the_name()
    {
        var function = Assert.IsType<MathFunction>(All(_parser.Parse("lim from {n -> infinity} a_n").Root).First(node => node is MathFunction));

        Assert.Equal("lim", function.Name);
        Assert.NotNull(function.Limit);
        Assert.DoesNotContain(All(_parser.Parse("lim from {n} a").Root), node => node is MathIdentifier { Text: "f" });
    }

    private IEnumerable<MathNode> All(MathNode node) =>
        node is MathRow row ? [row, .. row.Children.SelectMany(All)] : [node];
}
