using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class HeaderVariantSeparationTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private readonly BlockTree _tree = new();

    private (TextDocument Document, PageStyle Page) Document(bool separate)
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        var page = document.Styles.Page.Find(document.InitialPageStyle)!;
        page.Header.Enabled = true;
        page.Header.Default.Add(new ParagraphBlock(document.NextId("p"), "Shared", DefaultStyleNames.Header));
        page.Footer.Enabled = true;
        page.Footer.Default.Add(new ParagraphBlock(document.NextId("p"), "Foot", DefaultStyleNames.Footer));
        page.FirstPageDifferent = true;
        page.EvenPagesDifferent = true;
        if (separate) new HeaderVariantCopies(new FragmentRemapper(new StoryCatalog(_tree), _tree, new PulseOffice.Documents.Objects.FrameChains())).Separate(document, page);
        return (document, page);
    }

    private string Text(BlockContainer? container) =>
        string.Join("|", _tree.Paragraphs(container ?? new BlockContainer()).Select(paragraph => paragraph.Text));

    [Fact]
    public void Turning_the_variants_on_gives_independent_copies_with_fresh_ids()
    {
        var (_, page) = Document(separate: true);
        Assert.NotNull(page.Header.First);
        Assert.NotNull(page.Header.Even);
        Assert.NotSame(page.Header.Default, page.Header.First);
        var ids = new[] { page.Header.Default, page.Header.First!, page.Header.Even!, page.Footer.Default, page.Footer.First!, page.Footer.Even! }
            .SelectMany(container => container.Blocks).Select(block => block.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Set(page.Header.First!, "Title");
        Assert.Equal("Shared", Text(page.Header.Default));
        Assert.Equal("Title", Text(page.Header.First));
    }

    [Fact]
    public void Separate_variants_cross_odt_and_docx()
    {
        foreach (var (writer, reader) in new (ITextDocumentWriter, ITextDocumentReader)[]
                 {
                     (new OdtWriter(), new OdtReader()),
                     (_composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)),
                 })
        {
            var (document, page) = Document(separate: true);
            Set(page.Header.First!, "Title");
            Set(page.Header.Even!, "Left");
            var read = Through(document, writer, reader);
            var back = read.Styles.Page.Find(read.InitialPageStyle)!;
            Assert.True(back.FirstPageDifferent);
            Assert.True(back.EvenPagesDifferent);
            Assert.Equal("Shared", Text(back.Header.Default));
            Assert.Equal("Title", Text(back.Header.First));
            Assert.Equal("Left", Text(back.Header.Even));
        }
    }

    [Fact]
    public void A_saved_odt_never_carries_a_duplicate_xml_id()
    {
        foreach (var document in new[] { Document(separate: false).Document, Document(separate: true).Document, OdtDocxParityTests.Rich() })
        {
            using var stream = new MemoryStream();
            Assert.True(new OdtWriter().Write(document, stream).Succeeded);
            stream.Position = 0;
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var ids = new[] { "content.xml", "styles.xml" }
                .Select(name => XDocument.Load(zip.GetEntry(name)!.Open()))
                .SelectMany(xml => xml.Descendants().Select(element => (string?)element.Attribute(XNamespace.Xml + "id")).OfType<string>())
                .ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
    }

    private void Set(BlockContainer container, string text)
    {
        var paragraph = (ParagraphBlock)container.Blocks[0];
        paragraph.Content = new PulseOffice.Text.Rich.TextParagraph(text) { StyleName = paragraph.StyleName, Runs = [new PulseOffice.Text.Rich.TextRun(text)] };
    }

    private TextDocument Through(TextDocument document, ITextDocumentWriter writer, ITextDocumentReader reader)
    {
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        var read = reader.Read(stream);
        Assert.True(read.Succeeded);
        return read.Value!;
    }
}
