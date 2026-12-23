using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round384OdpTableLookCharactersTests
{
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";

    [Fact]
    public void The_bold_of_a_cell_look_is_also_on_the_cell_paragraphs_and_reads_back_as_the_look()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var theme = themes.Find("Light")!;
        var master = masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.Add(new ObjectElement
        {
            Id = "t1",
            Bounds = new DocumentRect(new Twip(500), new Twip(500), new Twip(6000), new Twip(3000)),
            Content = new DataTableObject
            {
                Id = "t1",
                Query = new DataQuerySource { ConnectionId = "", Sql = "" },
                Snapshot = new DataSnapshot { Columns = [new DataColumn("A", DataValueKind.Text)], Rows = [["x"]] },
                Style = new DataTableStyle { OwnLook = true },
                CellFormats = [new TableCellFormat(0, 0, CellVerticalAlign.Top) { Look = new TableCellLook { Bold = true } }],
            },
        });
        using var stream = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, stream).Succeeded);

        using (var zip = new ZipArchive(new MemoryStream(stream.ToArray()), ZipArchiveMode.Read))
        {
            using var entry = zip.GetEntry("content.xml")!.Open();
            var content = XDocument.Load(entry);
            var paragraph = content.Descendants(Text + "p").Single(p => p.Value == "x");
            var name = (string?)paragraph.Attribute(Text + "style-name");
            var style = content.Descendants(Style + "style").Single(s => (string?)s.Attribute(Style + "name") == name);
            Assert.Equal("paragraph", (string?)style.Attribute(Style + "family"));
            Assert.Equal("bold", (string?)style.Element(Style + "text-properties")?.Attribute(Fo + "font-weight"));
        }

        stream.Position = 0;
        var table = new OdpReader(themes, masters).Read(stream).Value!.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<DataTableObject>().Single();
        Assert.Empty(table.CellTexts);
        Assert.Contains(table.CellFormats, format => format.Look?.Bold == true);
    }
}
