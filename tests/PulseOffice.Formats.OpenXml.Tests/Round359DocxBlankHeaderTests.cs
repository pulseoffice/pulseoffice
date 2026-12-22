using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round359DocxBlankHeaderTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static MemoryStream Source()
    {
        var source = new MemoryStream();
        using (var package = WordprocessingDocument.Create(source, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            var annex = main.AddNewPart<HeaderPart>();
            annex.Header = new W.Header(new W.Paragraph(new W.Run(new W.Text("Allegato"))));
            var blank = main.AddNewPart<HeaderPart>();
            blank.Header = new W.Header(new W.Paragraph());
            main.Document = new W.Document(new W.Body(
                new W.Paragraph(new W.ParagraphProperties(Section(main, annex, 16838)), new W.Run(new W.Text("Annex"))),
                new W.Paragraph(new W.Run(new W.Text("Again portrait"))),
                Section(main, blank, 16000)));
        }
        source.Position = 0;
        return source;
    }

    private static W.SectionProperties Section(MainDocumentPart main, HeaderPart header, uint height) => new(
        new W.HeaderReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(header) },
        new W.PageSize { Width = 11906, Height = height },
        new W.PageMargin { Top = 1440, Bottom = 1440, Left = 1440, Right = 1440, Header = 720, Footer = 720 });

    [Fact]
    public void A_section_without_header_after_one_with_a_header_does_not_inherit_it()
    {
        using var source = Source();
        var document = _composer.Reader(DocxFlavour.Document).Read(source).Value!;
        var last = document.Body.Blocks.OfType<ParagraphBlock>().Last();
        Assert.False(StyleOf(document, last).Header.Enabled);

        using var written = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, written).Succeeded);
        written.Position = 0;
        using (var package = WordprocessingDocument.Open(written, false))
        {
            var sections = package.MainDocumentPart!.Document!.Body!.Descendants<W.SectionProperties>().ToList();
            Assert.All(sections, section => Assert.NotEmpty(section.Elements<W.HeaderReference>()));
        }

        written.Position = 0;
        var again = _composer.Reader(DocxFlavour.Document).Read(written).Value!;
        Assert.False(StyleOf(again, again.Body.Blocks.OfType<ParagraphBlock>().Last()).Header.Enabled);
        Assert.True(StyleOf(again, again.Body.Blocks.OfType<ParagraphBlock>().First()).Header.Enabled);
    }

    private static PageStyle StyleOf(TextDocument document, ParagraphBlock paragraph)
    {
        var name = document.InitialPageStyle;
        foreach (var block in document.Body.Blocks.OfType<ParagraphBlock>())
        {
            if (block.Content.PageStyleName is { } style) name = style;
            if (block == paragraph) break;
        }
        return document.Styles.Page.Find(name)!;
    }
}
