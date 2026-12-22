using Xunit;

namespace PulseOffice.Formulas.Tests;

public sealed class Round355FormulaTests
{
    private readonly FormulaParser _parser = new();

    [Fact]
    public void From_and_to_give_the_limits_of_a_large_operator()
    {
        var root = _parser.Parse("int from a to b f").Root;
        var integral = Assert.IsType<MathLargeOperator>(root is MathRow row ? row.Children[0] : root);

        Assert.Equal(new MathIdentifier("a"), integral.Lower);
        Assert.Equal(new MathIdentifier("b"), integral.Upper);
        Assert.Empty(new FormulaDiagnostics().Check("int from a to b f"));
    }

    [Fact]
    public void A_single_italic_letter_is_wider_than_its_glyph_by_an_italic_correction()
    {
        var layout = new FormulaLayout(new FixedMetrics());

        Assert.True(layout.Measure(new MathIdentifier("f"), 10).Width > 5);
    }

    [Fact]
    public void The_frame_inset_grows_with_the_font_size() =>
        Assert.True(FormulaFrame.Inset(20) > FormulaFrame.Inset(10));

    private sealed class FixedMetrics : IGlyphMetrics
    {
        public double Width(string text, double size) => text.Length * size / 2;

        public double Height(double size) => size;
    }
}
