using System.IO.Compression;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public class DirectTestOdtImagePixelsTests
{
    private static readonly byte[] PngHeader =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x01, 0xE3, 0x00, 0x00, 0x00, 0x96, 0x08, 0x06, 0x00, 0x00, 0x00,
    ];

    [Fact]
    public void An_image_written_by_another_application_gets_its_pixel_size_from_the_picture()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Add(new ParagraphBlock("p1", "text", DefaultStyleNames.Standard));
        var image = new RasterImageObject { Id = "r", Data = PngHeader, MediaType = "image/png" };
        document.Objects.Add(new AnchoredObject("img", new ParagraphAnchor("p1"), new EmbeddedContent(image), new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(2))));
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);

        var read = new OdtReader().Read(new MemoryStream(stream.ToArray())).Value!;

        var raster = (RasterImageObject)((EmbeddedContent)Assert.Single(read.Objects.All).Content).Value;
        Assert.Equal((483, 150), (raster.PixelWidth, raster.PixelHeight));
    }
}

public class DirectTestOdtEmptyBodyTests
{
    [Fact]
    public void A_text_body_without_any_block_is_read_with_one_empty_paragraph()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            using (var mime = new StreamWriter(zip.CreateEntry("mimetype").Open())) mime.Write("application/vnd.oasis.opendocument.text");
            using var content = new StreamWriter(zip.CreateEntry("content.xml").Open());
            content.Write("<office:document-content xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" office:version=\"1.2\"><office:body><office:text/></office:body></office:document-content>");
        }
        stream.Position = 0;

        var read = new OdtReader().Read(stream);

        Assert.True(read.Succeeded);
        var paragraph = Assert.IsType<ParagraphBlock>(Assert.Single(read.Value!.Body.Blocks));
        Assert.Equal(string.Empty, paragraph.Text);
    }
}
