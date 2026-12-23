using System.IO.Compression;
using System.Text;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round388EmptyPlaceholderFormatTests
{
    private const string Namespaces =
        "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:style=\"urn:oasis:names:tc:opendocument:xmlns:style:1.0\" " +
        "xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\" xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" " +
        "xmlns:fo=\"urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0\" xmlns:svg=\"urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0\" " +
        "xmlns:presentation=\"urn:oasis:names:tc:opendocument:xmlns:presentation:1.0\" office:version=\"1.3\"";

    private const string Styles =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document-styles " + Namespaces + "><office:styles>" +
        "<style:style style:name=\"Title_20_Slide-title\" style:family=\"presentation\"><style:text-properties fo:font-size=\"32pt\"/></style:style>" +
        "</office:styles><office:master-styles><style:master-page style:name=\"Title_20_Slide\"/></office:master-styles></office:document-styles>";

    private const string Content =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document-content " + Namespaces + "><office:automatic-styles>" +
        "<style:style style:name=\"pr1\" style:family=\"presentation\" style:parent-style-name=\"Title_20_Slide-title\"/>" +
        "<style:style style:name=\"P1\" style:family=\"paragraph\"><style:paragraph-properties fo:text-align=\"center\"/><style:text-properties fo:font-size=\"40pt\" fo:font-weight=\"bold\"/></style:style>" +
        "</office:automatic-styles><office:body><office:presentation><draw:page draw:name=\"p1\" draw:master-page-name=\"Title_20_Slide\">" +
        "<draw:frame presentation:style-name=\"pr1\" draw:text-style-name=\"P1\" presentation:class=\"title\" presentation:placeholder=\"true\" svg:x=\"1cm\" svg:y=\"1cm\" svg:width=\"20cm\" svg:height=\"3cm\">" +
        "<draw:text-box/></draw:frame></draw:page></office:presentation></office:body></office:document-content>";

    [Fact]
    public void An_empty_title_keeps_the_format_of_its_frame()
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(archive, "mimetype", "application/vnd.oasis.opendocument.presentation");
            Add(archive, "styles.xml", Styles);
            Add(archive, "content.xml", Content);
        }
        buffer.Position = 0;
        var result = new OdpReader(new ThemeCatalog(), new MasterFactory()).Read(buffer);

        var title = result.Value!.Slides[0].Elements.OfType<TextElement>().Single(e => e.Text.Role == PlaceholderRole.Title).Text.Paragraphs.Single();
        Assert.Equal(40, title.FontSize);
        Assert.Equal(TextAlign.Center, title.Align);
    }

    private void Add(ZipArchive archive, string name, string text)
    {
        using var stream = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
    }
}
