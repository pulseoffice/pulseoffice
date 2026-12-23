using PulseOffice.Document.Commands;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class LinuxF12FolioDocxTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Document() => new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();

    private TextDocument Docx(TextDocument document)
    {
        using var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
    }

    private TextDocument Odt(TextDocument document)
    {
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;
        return new OdtReader().Read(stream).Value!;
    }

    private TextDocument Enveloped()
    {
        var document = Document();
        var tree = new BlockTree();
        var stories = new StoryCatalog(tree);
        var envelopes = new Envelopes(new StyleEditing(new StyleReferences(stories, tree), new FragmentRemapper(stories, tree, new PulseOffice.Documents.Objects.FrameChains())), new PulseOffice.Documents.Fields.MergeFieldText(new PulseOffice.Documents.Fields.GuillemetPlaceholder()));
        envelopes.Insert(document, new UndoStack(), new EnvelopeRequest("Ditta Esempio\nVia Roma 1", "Mittente Prova", envelopes.Formats[0]));
        return document;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_envelope_page_keeps_its_addresses_and_drop(bool docx)
    {
        var original = Enveloped();
        var again = docx ? Docx(original) : Odt(original);

        var paragraphs = again.Body.Blocks.OfType<ParagraphBlock>().ToList();
        Assert.Equal(["Mittente Prova", "Ditta Esempio", "Via Roma 1"], paragraphs.Take(3).Select(paragraph => paragraph.Text));
        var page = again.Styles.Page.Find(paragraphs[0].Content.PageStyleName ?? again.InitialPageStyle)!;
        Assert.Equal(original.Styles.Page.Find("Envelope")!.Width, page.Width);
        var drop = original.Body.Blocks.OfType<ParagraphBlock>().ElementAt(1).Content.SpaceBefore;
        Assert.True(drop > 50);
        Assert.Equal(drop, new DirectFormatting().Paragraph(paragraphs[1].Content).SpaceBefore!.Value, 0);
    }

    private TextDocument Master()
    {
        var document = Document();
        document.Styles.Page.Add(new PageStyle("Wide") { Size = new DocumentSize(new Twip(16838), new Twip(11906)) });
        var two = new ParagraphBlock("p2", "Pagina due");
        two.Content = two.Content with { PageBreakBefore = true };
        var wide = new ParagraphBlock("p3", "Pagina orizzontale");
        wide.Content = wide.Content with { PageStyleName = "Wide" };
        var seven = new ParagraphBlock("p4", "Pagina sette");
        seven.Content = seven.Content with { PageStyleName = document.InitialPageStyle, PageNumberRestart = 7 };
        var section = new SectionBlock("s1", "f21", new BlockContainer([new ParagraphBlock("p1", "Pagina uno"), two, wide, seven])) { LinkedFile = "f21.odt" };
        document.Body.Replace([new ParagraphBlock("p0", "Master"), section, new ParagraphBlock("p5", "Fine")]);
        return document;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_linked_subdocument_keeps_its_page_breaks(bool docx)
    {
        var again = docx ? Docx(Master()) : Odt(Master());

        var section = Assert.Single(again.Body.Blocks.OfType<SectionBlock>());
        Assert.Equal("f21.odt", section.LinkedFile);
        var inner = section.Content.Blocks.OfType<ParagraphBlock>().ToList();
        Assert.Equal(["Pagina uno", "Pagina due", "Pagina orizzontale", "Pagina sette"], inner.Select(paragraph => paragraph.Text));
        Assert.True(inner[1].Content.PageBreakBefore == true || inner[1].Content.PageStyleName is not null);
        Assert.Equal(new Twip(16838), again.Styles.Page.Find(inner[2].Content.PageStyleName!)!.Width);
        Assert.Equal(7, inner[3].Content.PageNumberRestart);
        Assert.Equal(new Twip(11906), again.Styles.Page.Find(inner[3].Content.PageStyleName!)!.Width);
    }
}
