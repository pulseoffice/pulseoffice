using Xunit;

namespace PulseOffice.Formulas.Tests;

public sealed class Round351FormulaTests
{
    private readonly FormulaParser _parser = new();

    [Fact]
    public void An_arrow_digraph_is_one_arrow_operator() =>
        Assert.Contains(All(_parser.Parse("x -> 0").Root), node => node is MathOperator { Text: "→" });

    [Fact]
    public void Lim_takes_its_subscript_as_a_limit_under_the_name()
    {
        var function = Assert.IsType<MathFunction>(All(_parser.Parse("lim_{x->0} x").Root).First(node => node is MathFunction));

        Assert.Equal("lim", function.Name);
        Assert.NotNull(function.Limit);
    }

    [Fact]
    public void A_limit_is_written_to_omml_as_a_lower_limit_of_the_function_name_and_read_back()
    {
        var syntax = new OmmlSyntax();
        var written = syntax.Write(_parser.Parse("lim_{n} a"));

        Assert.Contains(written.Descendants(), element => element.Name.LocalName == "limLow");
        Assert.NotNull(Assert.IsType<MathFunction>(All(syntax.Read(written).Root).First(node => node is MathFunction)).Limit);
    }

    [Fact]
    public void Adjacent_letters_are_a_product_of_italic_variables_without_a_warning()
    {
        Assert.Empty(new FormulaDiagnostics().Check("4ac"));
        Assert.Contains(All(_parser.Parse("4ac").Root), node => node is MathRow { Children: [MathIdentifier { Text: "a" }, MathIdentifier { Text: "c" }] });
    }

    [Fact]
    public void A_misspelt_command_is_still_reported() =>
        Assert.Equal("sqr", Assert.Single(new FormulaDiagnostics().Check("sqr{x}")).Detail);

    [Fact]
    public void An_integral_leaves_room_before_its_body()
    {
        var layout = new FormulaLayout(new FixedMetrics());
        var integral = layout.Measure(new MathLargeOperator("∫", new MathIdentifier("f")), 10);

        Assert.True(integral.Width >= 8 + 2 + 10 * 0.15 + 5, integral.Width.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private IEnumerable<MathNode> All(MathNode node) =>
        node is MathRow row ? [row, .. row.Children.SelectMany(All)] : [node];

    private sealed class FixedMetrics : IGlyphMetrics
    {
        public double Width(string text, double size) => text.Length * size / 2;

        public double Height(double size) => size;
    }
}
