using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round367NoteReferenceFormatTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Sample()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        var noted = new ParagraphBlock("noted", "Frase con nota") { Marks = [new NoteMark(14, "fn1")] };
        var references = new ParagraphBlock("refs", new TextParagraph(string.Empty).WithRuns([
            new TextRun("Pagina "), new TextRun("1") { Field = TextFieldKind.NoteReference, FieldArgument = "fn1", FieldDetail = new FieldDetail { Format = ReferenceFormats.Page } },
            new TextRun(" "), new TextRun("sopra") { Field = TextFieldKind.NoteReference, FieldArgument = "fn1", FieldDetail = new FieldDetail { Format = ReferenceFormats.Direction } },
            new TextRun(" "), new TextRun("1") { Field = TextFieldKind.NoteReference, FieldArgument = "fn1" }]));
        document.Body.Replace([noted, references]);
        document.Notes.Add(new Note("fn1", NoteKind.Footnote, new BlockContainer([new ParagraphBlock("fn1p", "uno due", DefaultStyleNames.Footnote)])));
        return document;
    }

    private IReadOnlyList<string?> Formats(ITextDocumentWriter writer, ITextDocumentReader reader)
    {
        using var stream = new MemoryStream();
        Assert.True(writer.Write(Sample(), stream).Succeeded);
        stream.Position = 0;
        var read = reader.Read(stream).Value!;
        var paragraph = read.Body.Blocks.OfType<ParagraphBlock>().Single(block => block.Text.StartsWith("Pagina", StringComparison.Ordinal));
        return [.. paragraph.Content.Runs.Where(run => run.Field == TextFieldKind.NoteReference).Select(run => run.FieldDetail?.Format)];
    }

    [Fact]
    public void Page_and_direction_of_a_note_reference_cross_docx() =>
        Assert.Equal([ReferenceFormats.Page, ReferenceFormats.Direction, null], Formats(_composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)));

    [Fact]
    public void Page_and_direction_of_a_note_reference_cross_odt() =>
        Assert.Equal([ReferenceFormats.Page, ReferenceFormats.Direction, null], Formats(new OdtWriter(), new OdtReader()));
}
