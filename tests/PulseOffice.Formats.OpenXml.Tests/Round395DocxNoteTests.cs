using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round395DocxNoteTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private MemoryStream Written()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock("p1", "Testo") { Marks = [new NoteMark(2, "f1"), new NoteMark(5, "e1")] }]);
        document.Notes.Add(new Note("f1", NoteKind.Footnote, new BlockContainer([new ParagraphBlock("f1p", "Piede", DefaultStyleNames.Footnote)])));
        document.Notes.Add(new Note("e1", NoteKind.Endnote, new BlockContainer([new ParagraphBlock("e1p", "Chiusura", DefaultStyleNames.Endnote)])));
        document.Notes.FootnoteSettings = document.Notes.FootnoteSettings with { FormatName = "a", Restart = NoteNumbering.Section };
        document.Notes.EndnoteSettings = document.Notes.EndnoteSettings with { FormatName = "I" };
        var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Sections_carry_the_note_numbering()
    {
        using var stream = Written();
        using var package = WordprocessingDocument.Open(stream, false);
        var section = package.MainDocumentPart!.Document!.Body!.Elements<W.SectionProperties>().Single();

        var footnote = section.GetFirstChild<W.FootnoteProperties>()!;
        Assert.Equal(W.NumberFormatValues.LowerLetter, footnote.GetFirstChild<W.NumberingFormat>()!.Val!.Value);
        Assert.Equal(W.RestartNumberValues.EachSection, footnote.GetFirstChild<W.NumberingRestart>()!.Val!.Value);
        Assert.Equal(W.NumberFormatValues.UpperRoman, section.GetFirstChild<W.EndnoteProperties>()!.GetFirstChild<W.NumberingFormat>()!.Val!.Value);
    }

    [Fact]
    public void Note_bodies_start_with_their_reference_mark_and_read_back_without_it()
    {
        using var stream = Written();
        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var main = package.MainDocumentPart!;
            Assert.Single(main.FootnotesPart!.Footnotes!.Descendants<W.FootnoteReferenceMark>());
            Assert.Single(main.EndnotesPart!.Endnotes!.Descendants<W.EndnoteReferenceMark>());
        }
        stream.Position = 0;

        var read = _composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        Assert.Equal("Piede", read.Notes.OfKind(NoteKind.Footnote).Single().Content.Blocks.OfType<ParagraphBlock>().Single().Text);
        Assert.Equal("Chiusura", read.Notes.OfKind(NoteKind.Endnote).Single().Content.Blocks.OfType<ParagraphBlock>().Single().Text);
    }
}
