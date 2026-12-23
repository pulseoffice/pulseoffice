using PulseOffice.Document.Embedding;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdfRangeLinkCodecTests
{
    private readonly OdfRangeLinkCodec _codec = new();

    [Theory]
    [InlineData("Sheet1", "Sheet1.A1:C3")]
    [InlineData("Q1 'net'", "'Q1 ''net'''.A1:C3")]
    [InlineData("North.East", "'North.East'.A1:C3")]
    public void Dde_items_quote_sheet_names_as_the_reference_suite_does_and_read_back(string sheet, string item)
    {
        var path = Path.Combine(PulseOffice.Testing.TestTemp.Root, "My book.ods");
        var link = new SheetRangeLink(path, sheet, "A1:C3");

        var source = _codec.DdeSource(link, "RangeLink_t1");

        Assert.Equal(item, (string?)source.Attribute(OdfPackage.Namespaces.Office + "dde-item"));
        Assert.StartsWith("file:", (string?)source.Attribute(OdfPackage.Namespaces.Office + "dde-topic"), StringComparison.Ordinal);
        Assert.Equal(link, _codec.FromDde(source));
    }

    [Fact]
    public void Absolute_references_lose_their_dollars_and_broken_items_are_ignored()
    {
        Assert.Equal(new SheetRangeLink("b.ods", "S", "A1:B2"), _codec.Parse("b.ods", "S.$A$1:$B$2"));
        Assert.Null(_codec.Parse("b.ods", "nodot"));
        Assert.Null(_codec.Parse("b.ods", "'unclosed.A1"));
    }
}
