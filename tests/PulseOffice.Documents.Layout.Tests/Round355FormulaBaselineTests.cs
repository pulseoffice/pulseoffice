using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;
using PulseOffice.Formulas;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round355FormulaBaselineTests
{
    private readonly FormulaInlineBaseline _baseline = new(new FormulaBaseline(new FormulaParser(), new FormulaLayout()));

    private static AnchoredObject Inline(FormulaObject value) =>
        new("o", new AsCharacterAnchor("p"), new EmbeddedContent(value), new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(40)));

    [Fact]
    public void A_fraction_sits_partly_below_the_text_baseline()
    {
        var descent = _baseline.Descent(Inline(new FormulaObject { Id = "f", Expression = "{a} over {b}" }));

        Assert.InRange(descent, 4, 36);
    }

    [Fact]
    public void A_text_box_keeps_its_bottom_on_the_baseline() =>
        Assert.Equal(0, _baseline.Descent(new AnchoredObject("t", new AsCharacterAnchor("p"), new TextBoxContent(new PulseOffice.Documents.Blocks.BlockContainer()), new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(40)))));
}
