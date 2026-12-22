using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round347DocxSectionTests
{
    private const string Namespace = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
    private const string Margins = "<w:pgMar w:top=\"1440\" w:right=\"1440\" w:bottom=\"1440\" w:left=\"1440\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/>";
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void A_final_column_section_stays_the_body_section_and_title_page_stays_on_its_own_section()
    {
        var body = $"<w:p><w:pPr><w:sectPr>{Margins}<w:titlePg/></w:sectPr></w:pPr><w:r><w:t>one</w:t></w:r></w:p>"
            + $"<w:p><w:r><w:t>two</w:t></w:r></w:p><w:sectPr><w:type w:val=\"continuous\"/>{Margins}<w:cols w:num=\"2\" w:space=\"720\"/></w:sectPr>";

        var sections = Written(Read(body)).Body!.Descendants<W.SectionProperties>().ToList();

        Assert.Equal(2, sections.Count);
        var last = sections[^1];
        Assert.IsType<W.Body>(last.Parent);
        Assert.Equal<short?>(2, last.GetFirstChild<W.Columns>()?.ColumnCount?.Value);
        Assert.Null(last.GetFirstChild<W.TitlePage>());
        Assert.NotNull(sections[0].GetFirstChild<W.TitlePage>());
    }

    [Fact]
    public void Header_and_footer_distances_survive_without_a_header_or_footer()
    {
        var read = Read($"<w:p><w:r><w:t>one</w:t></w:r></w:p><w:sectPr>{Margins}</w:sectPr>");

        var margin = Written(read).Body!.Descendants<W.PageMargin>().Single();

        Assert.Equal(708u, margin.Footer?.Value);
        Assert.Equal(708u, margin.Header?.Value);
        Assert.Equal(1440, margin.Bottom?.Value);
    }

    private W.Document Written(TextDocument document)
    {
        var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        using var package = WordprocessingDocument.Open(stream, false);
        return (W.Document)package.MainDocumentPart!.Document!.CloneNode(true);
    }

    private TextDocument Read(string body)
    {
        var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            package.AddMainDocumentPart().Document = new W.Document($"<w:document {Namespace}><w:body>{body}</w:body></w:document>");
        stream.Position = 0;
        return _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
    }
}
