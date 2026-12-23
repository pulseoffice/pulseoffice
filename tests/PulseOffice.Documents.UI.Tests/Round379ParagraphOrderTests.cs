using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round379ParagraphOrderTests
{
    [Fact]
    public void The_remembered_order_follows_each_revision_and_finds_new_paragraphs()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        var target = new ParagraphBlock(document.NextId("p"), new TextParagraph("target"));
        document.Body.Add(target);
        var tree = new BlockTree();
        var order = new ParagraphOrder(new StoryCatalog(tree), tree);
        var before = order.IndexOf(document, target.Id);

        var above = new ParagraphBlock(document.NextId("p"), new TextParagraph("above"));
        document.Body.Insert(0, above);
        Assert.Equal(0, order.IndexOf(document, above.Id));
        document.Raise();

        Assert.Equal(before + 1, order.IndexOf(document, target.Id));
        Assert.True(order.Compare(document, new DocumentPosition(above.Id, 0), new DocumentPosition(target.Id, 0)) < 0);
    }
}
