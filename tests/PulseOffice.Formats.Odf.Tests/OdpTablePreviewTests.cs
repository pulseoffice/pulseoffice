using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.Packaging;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdpTablePreviewTests
{
    private readonly XNamespace _draw = OdfPackage.Namespaces.Draw;
    private readonly XNamespace _table = OdfPackage.Namespaces.Table;
    private readonly XNamespace _xlink = "http://www.w3.org/1999/xlink";
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private MemoryStream Written(Action<XDocument> change, IReadOnlyList<TableCellFormat>? formats = null)
    {
        var theme = _themes.Find("Light")!;
        var master = _masters.CreateStandard(theme);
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
                Style = new DataTableStyle { OwnLook = formats is not null },
                CellFormats = formats ?? [],
            },
        });
        var stream = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, stream).Succeeded);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("content.xml")!;
            XDocument content;
            using (var input = entry.Open()) content = XDocument.Load(input);
            change(content);
            entry.Delete();
            using var output = archive.CreateEntry("content.xml").Open();
            content.Save(output, SaveOptions.DisableFormatting);
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void A_table_frame_preview_picture_is_not_read_as_an_image()
    {
        using var stream = Written(content =>
            content.Descendants(_table + "table").Single().Parent!.Add(new XElement(_draw + "image", new XAttribute(_xlink + "href", "Pictures/TablePreview1.svm"))));

        var back = new OdpReader(_themes, _masters).Read(stream);

        Assert.True(back.Succeeded);
        var contents = back.Value!.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).ToList();
        Assert.Single(contents.OfType<DataTableObject>());
        Assert.Empty(contents.OfType<PulseOffice.Drawing.Assets.RasterImageObject>());
    }

    [Fact]
    public void A_row_default_cell_style_gives_its_cells_their_look()
    {
        TableCellFormat[] formats = [new(TableCellFormat.HeaderRow, 0, CellVerticalAlign.Top) { Look = new TableCellLook { FillHex = "#4F81BD" } }, new(0, 0, CellVerticalAlign.Top) { Look = new TableCellLook { FillHex = "#D0D8E7" } }];
        using var stream = Written(content =>
        {
            foreach (var cell in content.Descendants(_table + "table-cell"))
            {
                var style = cell.Attribute(_table + "style-name")!;
                cell.Parent!.SetAttributeValue(_table + "default-cell-style-name", style.Value);
                style.Remove();
            }
        }, formats);

        var table = new OdpReader(_themes, _masters).Read(stream).Value!.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<DataTableObject>().Single();

        Assert.Equal(2, table.CellFormats.Count(format => format.Look?.FillHex is not null));
    }
}
