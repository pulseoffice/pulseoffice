using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round347IndexInsertionTests
{
    private sealed class NoFacts : PulseOffice.Documents.Fields.IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => null;

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => null;

        public int? PageCount => 1;
    }

    [Fact]
    public void AnIndexInsertedInsideAParagraphSplitsItAtTheCaret()
    {
        var f = new Fixture();
        f.Document.Body.Replace([new ParagraphBlock("p1", "Lorem ipsum", DefaultStyleNames.TextBody)]);

        f.IndexEditing.Insert(f.Document, f.History, new DocumentPosition("p1", 6), new IndexDefinition(IndexKind.Alphabetical), new NoFacts());

        var blocks = f.Document.Body.Blocks;
        Assert.Equal(3, blocks.Count);
        Assert.Equal("Lorem ", Assert.IsType<ParagraphBlock>(blocks[0]).Text);
        Assert.True(Assert.IsType<SectionBlock>(blocks[1]).IsIndex);
        Assert.Equal("ipsum", Assert.IsType<ParagraphBlock>(blocks[2]).Text);

        f.History.Undo();

        Assert.Equal("Lorem ipsum", Assert.IsType<ParagraphBlock>(Assert.Single(f.Document.Body.Blocks)).Text);
        Assert.False(f.History.CanUndo);
    }
}
