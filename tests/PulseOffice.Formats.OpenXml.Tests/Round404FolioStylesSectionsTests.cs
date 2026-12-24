using System.IO.Compression;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round404FolioStylesSectionsTests
{
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Fresh(params string[] paragraphs)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        foreach (var text in paragraphs) document.Body.Add(new ParagraphBlock(document.NextId("p"), text, DefaultStyleNames.Standard));
        return document;
    }

    private MemoryStream Written(TextDocument document, ITextDocumentWriter writer)
    {
        var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    private TextDocument Read(Stream stream, ITextDocumentReader reader)
    {
        var read = reader.Read(stream);
        Assert.True(read.Succeeded);
        return read.Value!;
    }

    private MemoryStream Docx(TextDocument document, Action<WordprocessingDocument> change)
    {
        var stream = Written(document, _composer.Writer(DocxFlavour.Document));
        using (var package = WordprocessingDocument.Open(stream, true)) change(package);
        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData("column")]
    [InlineData("page")]
    public void A_break_inside_a_docx_paragraph_splits_it_and_survives_a_round_trip(string kind)
    {
        using var stream = Docx(Fresh("x"), package =>
        {
            var paragraph = package.MainDocumentPart!.Document!.Body!.Elements<W.Paragraph>().First();
            paragraph.RemoveAllChildren<W.Run>();
            paragraph.Append(
                new W.Run(new W.Text("Before")),
                new W.Run(new W.RunProperties(new W.Bold()), new W.Text("Bo"), new W.Break { Type = kind == "page" ? W.BreakValues.Page : W.BreakValues.Column }, new W.Text("ld")),
                new W.Run(new W.Text("After")));
        });

        var document = Read(stream, _composer.Reader(DocxFlavour.Document));
        var again = Read(Written(document, _composer.Writer(DocxFlavour.Document)), _composer.Reader(DocxFlavour.Document));

        foreach (var read in new[] { document, again })
        {
            var paragraphs = read.Body.Blocks.OfType<ParagraphBlock>().ToList();
            Assert.Equal(["BeforeBo", "ldAfter"], paragraphs.Take(2).Select(paragraph => paragraph.Text));
            Assert.Equal(kind == "page", paragraphs[1].Content.PageBreakBefore == true);
            Assert.Equal(kind == "column", paragraphs[1].Content.ColumnBreakBefore == true);
            Assert.True(paragraphs[1].Content.Runs[0].Bold);
            Assert.True(paragraphs[0].Content.Runs[^1].Bold);
        }
    }

    [Fact]
    public void A_docx_numbering_style_keeps_its_name_and_link_in_odt_and_docx()
    {
        using var stream = Docx(Fresh("Item"), package =>
        {
            var main = package.MainDocumentPart!;
            var numbering = main.NumberingDefinitionsPart!.Numbering!;
            numbering.RemoveAllChildren();
            numbering.Append(
                new W.AbstractNum(new W.StyleLink { Val = "OurList" },
                    new W.Level(new W.StartNumberingValue { Val = 1 }, new W.NumberingFormat { Val = W.NumberFormatValues.Decimal }, new W.LevelText { Val = "%1." }) { LevelIndex = 0 }) { AbstractNumberId = 0 },
                new W.AbstractNum(new W.NumberingStyleLink { Val = "OurList" }) { AbstractNumberId = 1 },
                new W.NumberingInstance(new W.AbstractNumId { Val = 0 }) { NumberID = 1 },
                new W.NumberingInstance(new W.AbstractNumId { Val = 1 }) { NumberID = 2 });
            main.StyleDefinitionsPart!.Styles!.Append(new W.Style(new W.StyleName { Val = "Our List" },
                new W.StyleParagraphProperties(new W.NumberingProperties(new W.NumberingId { Val = 2 }))) { Type = W.StyleValues.Numbering, StyleId = "OurList", CustomStyle = true });
            var first = main.Document!.Body!.Elements<W.Paragraph>().First();
            var properties = first.ParagraphProperties ?? first.PrependChild(new W.ParagraphProperties());
            properties.NumberingProperties = new W.NumberingProperties(new W.NumberingLevelReference { Val = 0 }, new W.NumberingId { Val = 2 });
        });

        var document = Read(stream, _composer.Reader(DocxFlavour.Document));

        var list = document.Styles.List.Find("Our List");
        Assert.True(list?.NumberingStyle);
        Assert.Equal("Our List", document.Body.Blocks.OfType<ParagraphBlock>().First().Content.ListStyleName);
        Assert.True(Read(Written(document, new OdtWriter()), new OdtReader()).Styles.List.Find("Our List")?.NumberingStyle);
        using var docx = Written(document, _composer.Writer(DocxFlavour.Document));
        using var package = WordprocessingDocument.Open(docx, false);
        var style = package.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Elements<W.Style>().Single(item => item.Type?.Value == W.StyleValues.Numbering);
        Assert.Equal("Our List", style.StyleName!.Val!.Value);
        Assert.Contains(package.MainDocumentPart.NumberingDefinitionsPart!.Numbering!.Descendants<W.StyleLink>(), link => link.Val!.Value == style.StyleId!.Value);
    }

    [Fact]
    public void A_custom_style_in_the_style_gallery_stays_there_through_docx_and_odt()
    {
        var document = Fresh("x");
        document.Styles.Paragraph.Replace(new ParagraphStyle("Enfasi") { ParentName = DefaultStyleNames.Standard, QuickStyle = true });
        document.Styles.Character.Replace(new CharacterStyle("Plain"));

        var docx = Read(Written(document, _composer.Writer(DocxFlavour.Document)), _composer.Reader(DocxFlavour.Document));
        var odt = Read(Written(docx, new OdtWriter()), new OdtReader());

        Assert.True(odt.Styles.Paragraph.Find("Enfasi")?.QuickStyle);
        Assert.False(odt.Styles.Character.Find("Plain")?.QuickStyle);
    }

    [Fact]
    public void Page_columns_balanced_before_a_section_are_a_column_section_in_odt_and_read_back()
    {
        var document = Fresh("One", "Two");
        document.Body.Add(new SectionBlock(document.NextId("sec"), "Tail", new BlockContainer([new ParagraphBlock(document.NextId("p"), "Tail", DefaultStyleNames.Standard)])));
        document.Styles.Page.Find(document.InitialPageStyle)!.Columns = new SectionColumns(3, Twip.FromCentimeters(1)) { BalancedBeforeSection = true };

        using var stream = Written(document, new OdtWriter());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            var styles = XDocument.Load(zip.GetEntry("styles.xml")!.Open());
            Assert.DoesNotContain(styles.Descendants(Style + "page-layout-properties").Elements(Style + "columns"), columns => (string?)columns.Attribute(Fo + "column-count") == "3");
            var body = XDocument.Load(zip.GetEntry("content.xml")!.Open()).Descendants(Text + "section").ToList();
            Assert.Equal(2, body.Count);
            Assert.Equal(["One", "Two"], body[0].Elements(Text + "p").Select(paragraph => paragraph.Value));
            Assert.NotEqual(Text + "section", body[1].Parent!.Name);
        }
        stream.Position = 0;

        var read = Read(stream, new OdtReader());

        Assert.Equal(3, read.Styles.Page.Find(read.InitialPageStyle)!.Columns.Count);
        Assert.True(read.Styles.Page.Find(read.InitialPageStyle)!.Columns.BalancedBeforeSection);
        Assert.Collection(read.Body.Blocks, first => Assert.IsType<ParagraphBlock>(first), second => Assert.IsType<ParagraphBlock>(second), third => Assert.Equal("Tail", Assert.IsType<SectionBlock>(third).Name));
        Assert.Equal(3, document.Styles.Page.Find(document.InitialPageStyle)!.Columns.Count);
    }
}
