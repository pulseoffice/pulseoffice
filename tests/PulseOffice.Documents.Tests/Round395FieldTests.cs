using System.Globalization;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round395FieldTests
{
    private sealed class Pages(string? page) : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => page;

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => null;

        public int? PageCount => null;
    }

    [Theory]
    [InlineData("-56.25", "-56,25")]
    [InlineData("1234.5", "+1.234,50")]
    [InlineData("0", "zero")]
    public void The_sign_written_in_the_negative_section_is_shown(string value, string expected)
    {
        var shown = new WordNumberPictures().Format(decimal.Parse(value, CultureInfo.InvariantCulture), "+#.##0,00;-#.##0,00;'zero'", CultureInfo.GetCultureInfo("it-IT"));

        Assert.Equal(expected, shown);
    }

    [Fact]
    public void A_plus_in_the_negative_section_shows_a_minus()
    {
        Assert.Equal("-7", new WordNumberPictures().Format(-7m, "0;+0", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("3", "")]
    [InlineData(null, "x")]
    public void A_number_reference_to_an_unnumbered_paragraph_is_empty_once_laid_out(string? page, string expected)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var target = new ParagraphBlock("t", new TextParagraph("Intro") { Runs = [new TextRun("Intro")] });
        target.State = new ParagraphState(target.Content, [new BookmarkMark(0, "mark", MarkEdge.Start), new BookmarkMark(5, "mark", MarkEdge.End)]);
        document.Body.Replace([target]);
        var stories = new StoryCatalog(new BlockTree());
        var source = new ReferenceFieldSource(new BookmarkCatalog(stories), stories, new DocumentOutline(new BlockTree(), new StyleResolver()), new InvariantFieldWords());
        var run = new TextRun("x") { Field = TextFieldKind.Bookmark, FieldArgument = "mark", FieldDetail = new FieldDetail { Format = ReferenceFormats.Number } };

        var value = source.Evaluate(run, new FieldContext(document, new FieldUpdate(new Pages(page), DateTime.MinValue), new Dictionary<string, int>()));

        Assert.Equal(expected, value.Text);
    }
}
