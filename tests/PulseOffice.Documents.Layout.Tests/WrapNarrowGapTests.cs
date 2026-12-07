using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;
using PulseOffice.Documents.Layout.Tree;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class WrapNarrowGapTests
{
    private static (IReadOnlyList<LayoutRect> Lines, LayoutRect Keep) Lay(WrapMode wrap, double x)
    {
        var f = new LayoutFixture(width: 300, height: 600);
        var block = f.Add(string.Join(' ', Enumerable.Repeat("ab", 150)));
        var content = new BlockContainer([new ParagraphBlock("fp", "box")]);
        f.Document.Objects.Add(new AnchoredObject("picture", new CharacterAnchor(block.Id), new TextBoxContent(content), new DocumentSize(Twip.FromPoints(100), Twip.FromPoints(60)))
        {
            Wrap = wrap,
            WrapSpacing = new Margins(Twip.FromPoints(9), Twip.Zero, Twip.FromPoints(9), Twip.Zero),
            Placement = new ObjectPlacement(Twip.FromPoints(x), Twip.FromPoints(20)),
        });
        var page = f.Layout().Pages[0];
        var frame = page.Objects.Single(item => item.ObjectId == "picture").Bounds;
        var keep = new LayoutRect(frame.X - 9, frame.Y, frame.Width + 18, frame.Height);
        return ([.. page.Lines.Where(line => line.ParagraphId == block.Id).Select(line => line.Bounds)], keep);
    }

    private static bool Beside(LayoutRect line, LayoutRect keep) => line.Y < keep.Bottom - 0.01 && line.Bottom > keep.Y + 0.01;

    [Theory]
    [InlineData(WrapMode.Parallel)]
    [InlineData(WrapMode.Optimal)]
    [InlineData(WrapMode.Right)]
    public void Text_never_enters_the_wrap_bounds_of_a_picture(WrapMode wrap)
    {
        var (lines, keep) = Lay(wrap, 140);
        Assert.Contains(lines, line => Beside(line, keep));
        Assert.All(lines.Where(line => Beside(line, keep)), line => Assert.True(line.Right <= keep.X + 0.01 || line.X >= keep.Right - 0.01, $"{line} overlaps {keep}"));
    }

    [Fact]
    public void A_narrow_gap_beside_a_picture_stays_empty()
    {
        var (lines, keep) = Lay(WrapMode.Parallel, 30);
        Assert.Contains(lines, line => Beside(line, keep));
        Assert.DoesNotContain(lines, line => Beside(line, keep) && line.Right <= keep.X + 0.01);
    }
}
