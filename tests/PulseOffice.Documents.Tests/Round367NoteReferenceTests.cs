using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round367NoteReferenceTests
{
    private sealed class Pages : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => paragraphId == "noted" ? "4" : null;

        public string? NoteCitation(string noteId) => "1";

        public string? ListLabel(string paragraphId) => null;

        public int? PageCount => null;
    }

    [Theory]
    [InlineData(ReferenceFormats.Page, "4")]
    [InlineData(ReferenceFormats.Direction, "above")]
    [InlineData(null, "1")]
    public void A_note_reference_shows_the_chosen_format(string? format, string expected)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var noted = new ParagraphBlock("noted", "Frase con nota") { Marks = [new NoteMark(14, "fn1")] };
        var here = new ParagraphBlock("here", "rimando");
        document.Body.Replace([noted, here]);
        document.Notes.Add(new Note("fn1", NoteKind.Footnote, new BlockContainer([new ParagraphBlock("fn1p", "uno")])));
        var stories = new StoryCatalog(new BlockTree());
        var source = new ReferenceFieldSource(new BookmarkCatalog(stories), stories, new DocumentOutline(new BlockTree(), new StyleResolver()), new InvariantFieldWords());
        var run = new TextRun("?") { Field = TextFieldKind.NoteReference, FieldArgument = "fn1", FieldDetail = format is null ? null : new FieldDetail { Format = format } };
        var context = new FieldContext(document, new FieldUpdate(new Pages(), DateTime.MinValue), new Dictionary<string, int> { ["noted"] = 0, ["here"] = 1 }) { Paragraph = here };

        Assert.Equal(expected, source.Evaluate(run, context).Text);
    }
}
