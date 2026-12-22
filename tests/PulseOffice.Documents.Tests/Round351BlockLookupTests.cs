using PulseOffice.Documents.Blocks;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round351BlockLookupTests
{
    [Fact]
    public void A_remembered_location_follows_blocks_inserted_before_it()
    {
        var tree = new BlockTree();
        var body = new BlockContainer([new ParagraphBlock("a", "a"), new ParagraphBlock("b", "b")]);

        Assert.Equal(1, tree.Locate(body, "b")!.Index);
        body.Insert(0, new ParagraphBlock("z", "z"));

        Assert.Equal(2, tree.Locate(body, "b")!.Index);
        Assert.Equal("b", tree.Locate(body, "b")!.Block.Id);
    }

    [Fact]
    public void A_block_inside_a_table_cell_is_found_with_its_path()
    {
        var tree = new BlockTree();
        var cell = new TableCell(new BlockContainer([new ParagraphBlock("in", "in")]));
        var body = new BlockContainer([new ParagraphBlock("a", "a"), new TableBlock("t", [new TableRow([cell])], [Foundation.Units.Twip.FromPoints(100)])]);

        var found = tree.Locate(body, "in")!;

        Assert.Equal([1, 0, 0, 0], found.Path.Steps);
        Assert.Same(found.Block, tree.Resolve(body, found.Path));
        Assert.Null(tree.Locate(body, "missing"));
    }
}
