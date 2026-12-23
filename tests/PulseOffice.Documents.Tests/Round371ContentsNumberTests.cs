using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round371ContentsNumberTests
{
    private readonly Fixture _f = new();

    private sealed class Numbered : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => "ii";

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => paragraphId == "h1" ? "1. " : null;

        public int? PageCount => 1;
    }

    [Fact]
    public void A_contents_entry_starts_with_the_number_of_its_heading()
    {
        _f.Document.Body.Replace([new ParagraphBlock("p0", string.Empty, DefaultStyleNames.TextBody), new ParagraphBlock("h1", "Primo capitolo", DefaultStyleNames.HeadingLevel(1))]);

        _f.IndexEditing.Insert(_f.Document, _f.History, new DocumentPosition("p0", 0), new IndexDefinition(IndexKind.Contents), new Numbered());

        var section = _f.IndexEditing.Indexes(_f.Document).Single();
        Assert.Contains(_f.Tree.Paragraphs(section.Content), paragraph => paragraph.Text.StartsWith("1. Primo capitolo", StringComparison.Ordinal));
    }
}
