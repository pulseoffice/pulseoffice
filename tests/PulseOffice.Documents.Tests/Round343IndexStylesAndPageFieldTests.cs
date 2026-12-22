using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round343IndexStylesAndPageFieldTests
{
    private readonly Fixture _f = new();

    private sealed class Pages : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => "3";

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => null;

        public int? PageCount => 3;
    }

    [Fact]
    public void An_index_brings_the_entry_styles_a_document_lacks_and_undo_takes_them_away()
    {
        foreach (var name in new[] { DefaultStyleNames.ContentsHeading, DefaultStyleNames.ContentsLevel(1), DefaultStyleNames.Index })
            _f.Document.Styles.Paragraph.Remove(name);
        _f.Document.Body.Replace([new ParagraphBlock("p1", string.Empty, DefaultStyleNames.TextBody), new ParagraphBlock("p2", "Uno", DefaultStyleNames.HeadingLevel(1))]);

        _f.IndexEditing.Insert(_f.Document, _f.History, new DocumentPosition("p1", 0), new IndexDefinition(IndexKind.Contents) { Title = "Indice" }, new Pages());

        Assert.NotNull(_f.Document.Styles.Paragraph.Find(DefaultStyleNames.ContentsLevel(1)));
        Assert.Equal(DefaultStyleNames.Index, _f.Document.Styles.Paragraph.Find(DefaultStyleNames.ContentsLevel(1))!.ParentName);
        Assert.NotNull(_f.Document.Styles.Paragraph.Find(DefaultStyleNames.Index));
        Assert.NotNull(_f.Document.Styles.Paragraph.Find(DefaultStyleNames.ContentsHeading));
        _f.History.Undo();
        Assert.Null(_f.Document.Styles.Paragraph.Find(DefaultStyleNames.ContentsLevel(1)));
    }

    [Fact]
    public void Updating_fields_writes_the_laid_out_page_into_a_body_page_field()
    {
        _f.Document.Body.Replace([new ParagraphBlock("p1", new TextParagraph(string.Empty).WithRuns([new TextRun("Page "), new TextRun("0") { Field = TextFieldKind.PageNumber }]))]);

        _f.FieldUpdater.Update(_f.Document, _f.History, new FieldUpdate(new Pages(), DateTime.Now));

        Assert.Equal("Page 3", _f.Document.Body.Blocks.OfType<ParagraphBlock>().Single().Text);
    }
}
