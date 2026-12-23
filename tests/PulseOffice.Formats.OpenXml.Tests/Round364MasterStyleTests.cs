using PulseOffice.Text.Rich;
using System.Text;
using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round364MasterStyleTests
{
    private const string Flat = """
        <?xml version="1.0" encoding="UTF-8"?>
        <office:document xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0" xmlns:style="urn:oasis:names:tc:opendocument:xmlns:style:1.0" xmlns:text="urn:oasis:names:tc:opendocument:xmlns:text:1.0" xmlns:draw="urn:oasis:names:tc:opendocument:xmlns:drawing:1.0" xmlns:fo="urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0" xmlns:svg="urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0" xmlns:presentation="urn:oasis:names:tc:opendocument:xmlns:presentation:1.0" office:version="1.3" office:mimetype="application/vnd.oasis.opendocument.presentation">
         <office:styles>
          <style:style style:name="Default-title" style:family="presentation"><style:text-properties fo:font-size="36pt" fo:font-weight="bold" fo:color="#991B1B"/></style:style>
          <style:style style:name="Default-outline1" style:family="presentation"><style:text-properties fo:font-size="22pt"/></style:style>
         </office:styles>
         <office:automatic-styles><style:page-layout style:name="PM1"><style:page-layout-properties fo:page-width="28cm" fo:page-height="15.75cm"/></style:page-layout></office:automatic-styles>
         <office:master-styles><style:master-page style:name="Default" style:page-layout-name="PM1"/></office:master-styles>
         <office:body><office:presentation><draw:page draw:name="One" draw:master-page-name="Default"/></office:presentation></office:body>
        </office:document>
        """;

    [Fact]
    public void The_master_title_and_outline_styles_reach_the_placeholders_of_new_slides()
    {
        var result = new OdpReader(new ThemeCatalog(), new MasterFactory()).Read(new MemoryStream(Encoding.UTF8.GetBytes(Flat)));
        var layout = result.Value!.Master.Template(SlideLayout.TitleAndContent);

        var title = layout.Placeholders.First(placeholder => placeholder.Role == PlaceholderRole.Title).Seed;
        var body = layout.Placeholders.First(placeholder => placeholder.Role == PlaceholderRole.Body).Seed;

        Assert.Equal((36d, true), (title.FontSize, title.Bold));
        Assert.Equal(0x991B1Bu, title.Color!.Value & 0x00FFFFFFu);
        Assert.Equal(22d, body.FontSize);
        Assert.True(body.Bullet);
    }
}
