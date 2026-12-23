using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round379TrailCacheTests
{
    [Fact]
    public void A_remembered_trail_follows_a_paragraph_inserted_above_it_even_before_the_document_is_raised()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        var target = new ParagraphBlock(document.NextId("p"), new TextParagraph("target"));
        document.Body.Add(target);
        var trails = new ContentTrails(new StoryCatalog(new BlockTree()));
        var before = trails.Find(document, target.Id).Order[0];

        document.Body.Insert(0, new ParagraphBlock(document.NextId("p"), new TextParagraph("above")));
        var after = trails.Find(document, target.Id);

        Assert.Equal(before + 1, after.Order[0]);
        Assert.Same(target, after.Paragraph);
        Assert.Same(target, after.Steps[0].Block);
    }
}
