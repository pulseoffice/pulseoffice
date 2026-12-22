using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round355WrapSpacingTests
{
    private static AnchoredObject Item() =>
        new("o", new ParagraphAnchor("p"), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(50), Twip.FromPoints(50))) { Wrap = WrapMode.None };

    [Fact]
    public void Turning_on_side_wrapping_leaves_a_gap_beside_the_object()
    {
        var item = Item();

        item.WrapText(WrapMode.Parallel);

        Assert.Equal(AnchoredObject.SideWrapSpacing, item.WrapSpacing);
    }

    [Fact]
    public void A_spacing_already_chosen_is_kept()
    {
        var item = Item();
        item.WrapSpacing = Margins.Uniform(Twip.FromPoints(2));

        item.WrapText(WrapMode.Left);

        Assert.Equal(Margins.Uniform(Twip.FromPoints(2)), item.WrapSpacing);
    }
}
