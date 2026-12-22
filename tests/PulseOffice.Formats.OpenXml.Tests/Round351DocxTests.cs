using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round351DocxTests
{
    private const string Namespace = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void One_column_keeps_the_default_gap_and_the_grid_pitch_is_kept()
    {
        var read = Read("<w:p><w:r><w:t>one</w:t></w:r></w:p><w:sectPr><w:cols w:space=\"720\"/><w:docGrid w:linePitch=\"360\"/></w:sectPr>");

        using var package = Package(Written(read));
        var section = package.MainDocumentPart!.Document!.Body!.Descendants<W.SectionProperties>().Last();

        Assert.Equal("720", section.GetFirstChild<W.Columns>()?.Space?.Value);
        Assert.Equal(360, section.GetFirstChild<W.DocGrid>()?.LinePitch?.Value);
    }

    [Fact]
    public void Core_properties_go_to_docProps_core_xml_beside_an_app_xml()
    {
        var document = Read("<w:p><w:r><w:t>one</w:t></w:r></w:p>");
        document.Properties.Title = "Title";

        using var package = Package(Written(document));

        Assert.Equal("/docProps/core.xml", package.CoreFilePropertiesPart?.Uri.OriginalString);
        Assert.Equal("PulseOffice", package.ExtendedFilePropertiesPart?.Properties?.Application?.Text);
        Assert.Equal("Title", package.PackageProperties.Title);
    }

    [Fact]
    public void A_last_first_author_is_a_person_and_reads_back_the_same()
    {
        var document = Read("<w:p><w:r><w:t>one</w:t></w:r></w:p>");
        document.Bibliography.Store(new BibliographySource("Knuth84", "book", new Dictionary<string, string> { ["author"] = "Knuth, Donald Ervin", ["title"] = "TeX" }));

        var stream = Written(document);
        using (var package = Package(stream))
        {
            var sources = string.Concat(package.MainDocumentPart!.CustomXmlParts.Select(part => new StreamReader(part.GetStream()).ReadToEnd()));
            Assert.Contains("<b:Last>Knuth</b:Last>", sources, StringComparison.Ordinal);
            Assert.DoesNotContain("<b:Corporate>", sources, StringComparison.Ordinal);
        }
        stream.Position = 0;

        Assert.Equal("Knuth, Donald Ervin", _composer.Reader(DocxFlavour.Document).Read(stream).Value!.Bibliography.Find("Knuth84")!.Value("author"));
    }

    [Fact]
    public void A_theme_font_is_written_back_as_a_theme_reference_while_its_face_is_unchanged()
    {
        var codec = new DocxCharacterCodec(new DocxValues(), new DocxBorders(new DocxValues()));

        var themed = codec.Elements(new CharacterProperties { Font = "Calibri", ThemeFont = new ThemeFontSlot(false, "Calibri") }).OfType<W.RunFonts>().Single();
        var replaced = codec.Elements(new CharacterProperties { Font = "Arial", ThemeFont = new ThemeFontSlot(false, "Calibri") }).OfType<W.RunFonts>().Single();

        Assert.Equal(W.ThemeFontValues.MinorHighAnsi, themed.AsciiTheme?.Value);
        Assert.Null(replaced.AsciiTheme);
        Assert.Equal(new ThemeFontSlot(true, "Cambria"), codec.Read(new W.RunProperties(new W.RunFonts { Ascii = "Cambria", AsciiTheme = W.ThemeFontValues.MajorHighAnsi })).ThemeFont);
    }

    [Fact]
    public void Word_built_in_body_text_and_caption_are_our_built_in_styles()
    {
        var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            main.Document = new W.Document($"<w:document {Namespace}><w:body><w:p><w:pPr><w:pStyle w:val=\"BodyText\"/></w:pPr><w:r><w:t>one</w:t></w:r></w:p></w:body></w:document>");
            main.AddNewPart<StyleDefinitionsPart>().Styles = new W.Styles($"<w:styles {Namespace}><w:style w:type=\"paragraph\" w:styleId=\"BodyText\"><w:name w:val=\"Body Text\"/></w:style><w:style w:type=\"paragraph\" w:styleId=\"Caption\"><w:name w:val=\"caption\"/></w:style></w:styles>");
        }
        stream.Position = 0;

        var document = _composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        Assert.NotNull(document.Styles.Paragraph.Find(DefaultStyleNames.TextBody));
        Assert.Null(document.Styles.Paragraph.Find("Body Text"));
        Assert.Null(document.Styles.Paragraph.Find("caption"));
    }

    private MemoryStream Written(TextDocument document)
    {
        var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    private WordprocessingDocument Package(MemoryStream stream)
    {
        stream.Position = 0;
        return WordprocessingDocument.Open(stream, false);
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
