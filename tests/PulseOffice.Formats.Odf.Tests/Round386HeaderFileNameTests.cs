using System.IO.Compression;
using PulseOffice.Foundation.Pages;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round386HeaderFileNameTests
{
    [Fact]
    public void File_name_and_path_fields_carry_their_display_and_read_back_exactly()
    {
        var source = Workbook.CreateDefault();
        source.PageStyles.Define("Nome", new PageSetup { Paper = new PaperCatalog().Find("a4")!, Header = new HeaderFooter("&F", "&Z&F", "&Z") });
        source.Sheets[0].PageStyleName = "Nome";
        using var stream = new MemoryStream();
        new OdsWriter().Write(source, stream);

        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var reader = new StreamReader(zip.GetEntry("styles.xml")!.Open());
            var styles = reader.ReadToEnd();
            Assert.Contains("text:display=\"name-and-extension\"", styles);
            Assert.Contains("text:display=\"path\"", styles);
            Assert.DoesNotContain("<text:file-name />", styles);
        }

        stream.Position = 0;
        var read = new OdsReader().Read(stream).Value!;
        Assert.Equal(new HeaderFooter("&F", "&Z&F", "&Z"), read.PageStyles.For(read.Sheets[0]).Setup.Header);
    }
}
