using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round363DocxProtectionTests
{
    private static readonly ProtectionKeys Keys = new();
    private static readonly ProtectionKey Typed = Keys.Create("abc");

    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Through(TextDocument document, ITextDocumentWriter writer, ITextDocumentReader reader)
    {
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        return reader.Read(stream).Value!;
    }

    private TextDocument Sample()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([
            new ParagraphBlock("p1", "Fisso"),
            new ParagraphBlock("p2", "Compilabile") { Marks = [new EditableRangeMark(0, "perm7", MarkEdge.Start), new EditableRangeMark(11, "perm7", MarkEdge.End)] },
        ]);
        return document;
    }

    [Fact]
    public void A_password_typed_in_the_app_reaches_docx_as_a_word_hash()
    {
        var document = Sample();
        document.Protection = new DocumentProtection(DocumentRestriction.ReadOnly, Typed);

        var docx = Through(document, _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document));

        Assert.True(docx.Protection.Key!.IsWord);
        Assert.True(Keys.Matches(docx.Protection.Key, "abc"));
        Assert.DoesNotContain(_composer.Writer(DocxFlavour.Document).CheckFidelity(document).Losses, loss => loss.Code == "DOCX026");
    }

    [Fact]
    public void The_word_hash_survives_odt_and_tracked_change_protection_gets_one()
    {
        var document = Sample();
        document.Protection = new DocumentProtection(DocumentRestriction.ReadOnly, Typed);
        var odt = Through(document, new OdtWriter(), new OdtReader());
        Assert.Equal(Typed.Word!.Hash, odt.Protection.Key!.Word!.Hash);

        var changes = Sample();
        changes.Changes.ProtectionKey = Keys.Digest("abc");
        changes.Changes.WordProtectionKey = Keys.WordKey("abc");
        changes.Changes.IsRecording = true;
        var docx = Through(changes, _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document));
        Assert.True(Keys.Matches(docx.Protection.Key, "abc"));
        Assert.Equal(changes.Changes.WordProtectionKey.Hash, Through(changes, new OdtWriter(), new OdtReader()).Changes.WordProtectionKey!.Hash);
    }

    [Fact]
    public void Editing_exceptions_cross_docx_and_odt()
    {
        foreach (var read in new[]
                 {
                     Through(Sample(), _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)),
                     Through(Sample(), new OdtWriter(), new OdtReader()),
                 })
        {
            var marks = read.Body.Blocks.OfType<ParagraphBlock>().Single(paragraph => paragraph.Text == "Compilabile").Marks.OfType<EditableRangeMark>().ToList();
            Assert.Equal([MarkEdge.Start, MarkEdge.End], marks.Select(mark => mark.Edge));
            Assert.Equal([0, 11], marks.Select(mark => mark.Offset));
            Assert.All(marks, mark => Assert.True(mark.ForEveryone));
            Assert.Single(marks.Select(mark => mark.RangeId).Distinct());
        }
    }
}
