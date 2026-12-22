using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round355DocxThemeTests
{
    private const string Namespace = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void Theme_font_references_are_written_with_a_theme_part_naming_their_faces()
    {
        var document = Read("<w:p><w:r><w:rPr><w:rFonts w:ascii=\"Cambria\" w:hAnsi=\"Cambria\" w:asciiTheme=\"majorHAnsi\" w:hAnsiTheme=\"majorHAnsi\"/></w:rPr><w:t>one</w:t></w:r></w:p>");

        using var package = Package(Written(document));

        var theme = package.MainDocumentPart!.ThemePart?.Theme;
        Assert.NotNull(theme);
        Assert.Equal("Cambria", theme!.ThemeElements!.FontScheme!.MajorFont!.LatinFont!.Typeface!.Value);
    }

    [Fact]
    public void A_document_without_theme_fonts_gets_no_theme_part()
    {
        using var package = Package(Written(Read("<w:p><w:r><w:t>one</w:t></w:r></w:p>")));

        Assert.Null(package.MainDocumentPart!.ThemePart);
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
