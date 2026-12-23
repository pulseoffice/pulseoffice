using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round387ChapterDisplayTests
{
    [Fact]
    public void A_name_only_chapter_field_says_so_because_the_default_display_is_number_and_name()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock("p1", new TextParagraph(string.Empty).WithRuns([new TextRun("x") { Field = TextFieldKind.Chapter }]))]);
        using var stream = new MemoryStream();
        Assert.True(new Odf.Odt.OdtWriter().Write(document, stream).Succeeded);

        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(stream.ToArray()));
        using var content = zip.GetEntry("content.xml")!.Open();
        var chapter = System.Xml.Linq.XDocument.Load(content).Descendants(System.Xml.Linq.XName.Get("chapter", "urn:oasis:names:tc:opendocument:xmlns:text:1.0")).Single();
        Assert.Equal("name", (string?)chapter.Attribute(System.Xml.Linq.XName.Get("display", "urn:oasis:names:tc:opendocument:xmlns:text:1.0")));
    }
}
