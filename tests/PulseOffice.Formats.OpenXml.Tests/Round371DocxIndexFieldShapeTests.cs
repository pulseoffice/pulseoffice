using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round371DocxIndexFieldShapeTests
{
    [Fact]
    public void A_one_entry_bibliography_ends_its_field_in_a_paragraph_of_its_own_and_reads_back_without_it()
    {
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace(
        [
            new SectionBlock("ix", "Bibliografia", new BlockContainer([new ParagraphBlock("e", "Rossi 2020")])) { Index = new IndexDefinition(IndexKind.Bibliography) },
            new ParagraphBlock("p", "Figura 1: Un quadrato"),
        ]);
        using var stream = new MemoryStream();
        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;

        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var paragraphs = package.MainDocumentPart!.Document!.Body!.Elements<W.SdtBlock>().Single().Descendants<W.Paragraph>().ToList();
            Assert.Equal(2, paragraphs.Count);
            Assert.Contains(paragraphs[0].Descendants<W.FieldChar>(), mark => mark.FieldCharType!.Value == W.FieldCharValues.Begin);
            Assert.DoesNotContain(paragraphs[0].Descendants<W.FieldChar>(), mark => mark.FieldCharType!.Value == W.FieldCharValues.End);
            Assert.Empty(paragraphs[1].Descendants<W.Text>());
        }
        stream.Position = 0;

        var read = composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        var section = read.Body.Blocks.OfType<SectionBlock>().Single();
        Assert.Single(section.Content.Blocks);
        Assert.Contains(read.Body.Blocks.OfType<ParagraphBlock>(), paragraph => paragraph.Text == "Figura 1: Un quadrato");
    }
}
