using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round375DocxNoteAndCaptionTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void A_sequence_field_is_written_in_the_complex_form_other_readers_keep()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var paragraph = new ParagraphBlock("p", string.Empty);
        paragraph.State = paragraph.State with
        {
            Content = paragraph.Content.WithRuns([new TextRun("Figura "), new TextRun("1") { Field = TextFieldKind.Sequence, FieldArgument = "Figura" }, new TextRun(": Un quadrato")]),
        };
        document.Body.Replace([paragraph]);
        using var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;

        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var body = package.MainDocumentPart!.Document!.Body!;
            Assert.Empty(body.Descendants<W.SimpleField>());
            Assert.Contains(body.Descendants<W.FieldCode>(), code => code.Text.TrimStart().StartsWith("SEQ Figura", StringComparison.Ordinal));
        }
        stream.Position = 0;

        var read = _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
        var runs = read.Body.Blocks.OfType<ParagraphBlock>().Single().Content.Runs;
        Assert.Contains(runs, run => run.Field == TextFieldKind.Sequence && run.Text == "1");
        Assert.Equal("Figura 1: Un quadrato", read.Body.Blocks.OfType<ParagraphBlock>().Single().Text);
    }

    [Fact]
    public void Note_numbering_of_an_earlier_section_that_differs_is_declared_when_merged()
    {
        const string ns = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
        var body = "<w:p><w:pPr><w:sectPr><w:footnotePr><w:numFmt w:val=\"lowerRoman\"/><w:numStart w:val=\"3\"/></w:footnotePr></w:sectPr></w:pPr><w:r><w:t>uno</w:t></w:r></w:p>"
                   + "<w:p><w:r><w:t>due</w:t></w:r></w:p><w:sectPr><w:footnotePr><w:numFmt w:val=\"upperLetter\"/></w:footnotePr></w:sectPr>";
        using var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            package.AddMainDocumentPart().Document = new W.Document($"<w:document {ns}><w:body>{body}</w:body></w:document>");
        stream.Position = 0;

        var result = _composer.Reader(DocxFlavour.Document).Read(stream);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DOCX285");
    }
}
