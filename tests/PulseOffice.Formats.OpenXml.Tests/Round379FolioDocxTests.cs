using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round379FolioDocxTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Document() => new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();

    private MemoryStream Write(TextDocument document)
    {
        var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    private TextDocument Read(MemoryStream stream)
    {
        stream.Position = 0;
        return _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
    }

    [Fact]
    public void The_last_of_uneven_columns_carries_no_space_attribute()
    {
        var document = Document();
        var style = document.Styles.Page.Find(document.InitialPageStyle)!;
        style.Columns = new SectionColumns(2, new Twip(500)) { Spans = [new ColumnSpan(new Twip(2500), new Twip(500)), new ColumnSpan(new Twip(6026), Twip.Zero)] };

        using var stream = Write(document);
        using var package = WordprocessingDocument.Open(stream, false);
        var columns = package.MainDocumentPart!.Document!.Descendants<W.Column>().ToList();

        Assert.Equal("500", columns[0].Space?.Value);
        Assert.Null(columns[1].Space);
        Assert.DoesNotContain("w:space=\"\"", columns[1].OuterXml);
    }
    
    [Fact]
    public void Text_without_proofing_crosses_docx_as_no_proof()
    {
        var document = Document();
        document.Body.Add(new ParagraphBlock(document.NextId("p"), new TextParagraph(string.Empty) { StyleName = DefaultStyleNames.Standard }
            .WithRuns([new TextRun("qwzzx") { Language = "zxx" }])));

        using var stream = Write(document);
        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var run = package.MainDocumentPart!.Document!.Body!.Descendants<W.Run>().Single(run => run.InnerText == "qwzzx");
            Assert.NotNull(run.RunProperties?.GetFirstChild<W.NoProof>());
            Assert.Null(run.RunProperties?.GetFirstChild<W.Languages>());
        }
        var read = Read(stream).Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Content.Runs).Single(run => run.Text == "qwzzx");

        Assert.Equal("zxx", read.Language);
    }

    private const string Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    private MemoryStream Sections(string body)
    {
        var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            using var writer = new StreamWriter(main.GetStream(FileMode.Create));
            writer.Write($"<w:document xmlns:w=\"{Word}\"><w:body>{body}</w:body></w:document>");
        }
        stream.Position = 0;
        return stream;
    }

    private const string Numbered = "<w:lnNumType w:countBy=\"1\" w:restart=\"continuous\"/>";

    [Fact]
    public void A_section_without_line_numbers_and_a_suppressed_paragraph_are_not_numbered()
    {
        using var stream = Sections(
            $"<w:p><w:pPr><w:suppressLineNumbers/></w:pPr><w:r><w:t>title</w:t></w:r></w:p>"
            + $"<w:p><w:pPr><w:sectPr>{Numbered}</w:sectPr></w:pPr><w:r><w:t>numbered</w:t></w:r></w:p>"
            + "<w:p><w:r><w:t>plain</w:t></w:r></w:p><w:sectPr><w:type w:val=\"continuous\"/></w:sectPr>");

        var result = _composer.Reader(DocxFlavour.Document).Read(stream);
        var paragraphs = new BlockTree().Paragraphs(result.Value!.Body).ToDictionary(paragraph => paragraph.Content.Text, paragraph => paragraph.Content.NumberLines);

        Assert.NotNull(result.Value.LineNumbering);
        Assert.False(paragraphs["title"]);
        Assert.Null(paragraphs["numbered"]);
        Assert.False(paragraphs["plain"]);
        using var written = Write(result.Value);
        using var package = WordprocessingDocument.Open(written, false);
        Assert.Equal(2, package.MainDocumentPart!.Document!.Descendants<W.SuppressLineNumbers>().Count());
    }

    [Fact]
    public void Sections_numbering_their_lines_differently_are_declared()
    {
        using var stream = Sections(
            $"<w:p><w:pPr><w:sectPr>{Numbered}</w:sectPr></w:pPr><w:r><w:t>one</w:t></w:r></w:p>"
            + "<w:p><w:r><w:t>two</w:t></w:r></w:p><w:sectPr><w:lnNumType w:countBy=\"5\" w:restart=\"newPage\"/></w:sectPr>");

        var result = _composer.Reader(DocxFlavour.Document).Read(stream);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DOCX286");
        Assert.Equal(1, result.Value!.LineNumbering!.Increment);
    }
}
