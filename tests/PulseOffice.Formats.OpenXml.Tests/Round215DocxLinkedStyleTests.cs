using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round215DocxLinkedStyleTests
{
    private const string Namespace = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void Linked_paragraph_and_character_styles_cross_docx()
    {
        var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            main.AddNewPart<StyleDefinitionsPart>().Styles = new W.Styles(
                $"<w:styles {Namespace}><w:style w:type=\"paragraph\" w:styleId=\"Callout\"><w:name w:val=\"Callout\"/><w:link w:val=\"CalloutChar\"/></w:style>"
                + "<w:style w:type=\"character\" w:styleId=\"CalloutChar\"><w:name w:val=\"Callout Char\"/><w:link w:val=\"Callout\"/></w:style></w:styles>");
            main.Document = new W.Document($"<w:document {Namespace}><w:body><w:p/></w:body></w:document>");
        }

        stream.Position = 0;
        var read = _composer.Reader(DocxFlavour.Document).Read(stream);
        Assert.True(read.Succeeded);
        var document = read.Value!;
        Assert.Equal("Callout Char", document.Styles.Paragraph.Find("Callout")!.LinkedStyleName);
        Assert.Equal("Callout", document.Styles.Character.Find("Callout Char")!.LinkedStyleName);

        var written = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, written).Succeeded);
        written.Position = 0;
        using var reopened = WordprocessingDocument.Open(written, false);
        var styles = reopened.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Elements<W.Style>().ToList();
        var paragraph = styles.Single(style => style.StyleName?.Val?.Value == "Callout");
        var character = styles.Single(style => style.StyleName?.Val?.Value == "Callout Char");
        Assert.Equal(character.StyleId!.Value, paragraph.LinkedStyle!.Val!.Value);
        Assert.Equal(paragraph.StyleId!.Value, character.LinkedStyle!.Val!.Value);
    }
}
