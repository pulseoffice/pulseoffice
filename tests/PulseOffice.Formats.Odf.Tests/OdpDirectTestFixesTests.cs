using System.IO.Compression;
using System.Text;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdpDirectTestFixesTests
{
    private const string Namespaces =
        "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:style=\"urn:oasis:names:tc:opendocument:xmlns:style:1.0\" " +
        "xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\" xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" " +
        "xmlns:fo=\"urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0\" xmlns:svg=\"urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0\" " +
        "xmlns:presentation=\"urn:oasis:names:tc:opendocument:xmlns:presentation:1.0\" office:version=\"1.3\"";

    private const string Shape =
        "<draw:custom-shape svg:x=\"{0}cm\" svg:y=\"1cm\" svg:width=\"2cm\" svg:height=\"2cm\"><draw:enhanced-geometry draw:type=\"diamond\" svg:viewBox=\"0 0 21600 21600\" draw:enhanced-path=\"M 10800 0 L 21600 10800 10800 21600 0 10800 Z N\"/></draw:custom-shape>";

    private Presentation Read(string automatic, string page)
    {
        var content = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document-content " + Namespaces + "><office:automatic-styles>" + automatic +
            "</office:automatic-styles><office:body><office:presentation><draw:page draw:name=\"p1\">" + page +
            "</draw:page></office:presentation></office:body></office:document-content>";
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(archive, "mimetype", "application/vnd.oasis.opendocument.presentation");
            Add(archive, "content.xml", content);
        }
        buffer.Position = 0;
        var result = new OdpReader(new ThemeCatalog(), new MasterFactory()).Read(buffer);
        Assert.True(result.Succeeded);
        return result.Value!;
    }

    private void Add(ZipArchive archive, string name, string text)
    {
        using var stream = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
    }

    [Fact]
    public void A_span_font_given_only_as_fo_font_family_is_read()
    {
        var deck = Read(
            "<style:style style:name=\"T1\" style:family=\"text\"><style:text-properties fo:font-family=\"'Liberation Serif'\"/></style:style>",
            "<draw:frame svg:x=\"1cm\" svg:y=\"1cm\" svg:width=\"8cm\" svg:height=\"2cm\"><draw:text-box><text:p><text:span text:style-name=\"T1\">serif words</text:span></text:p></draw:text-box></draw:frame>");

        var text = Assert.Single(deck.Slides[0].Elements.OfType<TextElement>());
        Assert.Contains(text.Text.Paragraphs.SelectMany(paragraph => paragraph.Runs), run => run.Text.Contains("serif", StringComparison.Ordinal) && run.Font == "Liberation Serif");
    }

    [Fact]
    public void An_unnamed_draw_group_becomes_a_slide_group_of_its_shapes()
    {
        var deck = Read(string.Empty, "<draw:g>" + string.Format(System.Globalization.CultureInfo.InvariantCulture, Shape, 1) + string.Format(System.Globalization.CultureInfo.InvariantCulture, Shape, 4) + "</draw:g>");

        var group = Assert.Single(deck.Slides[0].Groups);
        Assert.Equal(2, group.Members.Count);
    }
}
