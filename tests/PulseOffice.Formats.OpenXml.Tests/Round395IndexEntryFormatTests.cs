using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round395IndexEntryFormatTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static TextDocument Marked()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock("p1", "Mela pomo")
        {
            Marks =
            [
                new IndexEntryMark(0, "Mela", MarkEdge.Point) { Key1 = "Frutta", MainEntry = true, Italic = true },
                new IndexEntryMark(5, "Pomo", MarkEdge.Point) { SeeAlso = "Vedi \"Mela\"" },
            ],
        }]);
        return document;
    }

    private static IReadOnlyList<IndexEntryMark> Marks(TextDocument document) =>
        [.. document.Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Marks).OfType<IndexEntryMark>()];

    private TextDocument Through(ITextDocumentWriter writer, ITextDocumentReader reader)
    {
        using var stream = new MemoryStream();
        Assert.True(writer.Write(Marked(), stream).Succeeded);
        stream.Position = 0;
        return reader.Read(stream).Value!;
    }

    [Fact]
    public void Main_italic_and_see_entries_cross_docx_and_odt()
    {
        foreach (var read in new[] { Through(_composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)), Through(new OdtWriter(), new OdtReader()) })
        {
            var marks = Marks(read);
            var main = marks.Single(mark => mark.Entry == "Mela");
            Assert.True(main.MainEntry);
            Assert.True(main.Italic);
            Assert.Equal("Frutta", main.Key1);
            var see = marks.Single(mark => mark.Entry == "Pomo");
            Assert.False(see.MainEntry);
            Assert.Equal("Vedi \"Mela\"", see.SeeAlso);
        }
    }
}
