using System.IO.Compression;
using System.Text.RegularExpressions;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class ConnectorSiteIndexTests
{
    private static readonly DocumentSize Size = new(Twip.FromCentimeters(3), Twip.FromCentimeters(2));

    private static string Part(MemoryStream stream, string name)
    {
        using var archive = new ZipArchive(new MemoryStream(stream.ToArray()));
        using var reader = new StreamReader(archive.Entries.First(entry => entry.FullName.EndsWith(name, StringComparison.Ordinal)).Open());
        return reader.ReadToEnd();
    }

    private static uint Attribute(string xml, string element, string attribute) =>
        uint.Parse(Regex.Match(xml, $"<a:{element} [^>]*{attribute}=\"(\\d+)\"").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

    private static MemoryStream Book(ShapeKind kind, ConnectorSite from, ConnectorSite to, bool connectorFirst = false)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        foreach (var (id, row, column) in new[] { ("a", 0, 0), ("b", 10, 6) })
            sheet.Objects.Add(new PlacedObject { Id = id, Content = new ShapeObject { Id = id, Shape = kind }, Anchor = new CellAddress(row, column), Size = Size });
        var connector = new SheetConnectors().Connect(sheet, sheet.Objects[0], sheet.Objects[1], "c", ConnectorKind.Elbow, from, to)!;
        if (connectorFirst) sheet.Objects.Insert(0, connector);
        else sheet.Objects.Add(connector);
        var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        return stream;
    }

    private static ConnectorObject Connector(MemoryStream stream)
    {
        stream.Position = 0;
        return new XlsxReader().Read(stream).Value!.Sheets[0].Objects.Select(item => item.Content).OfType<ConnectorObject>().Single();
    }

    [Theory]
    [InlineData(ShapeKind.Hexagon, ConnectorSite.Right, 0U)]
    [InlineData(ShapeKind.Ellipse, ConnectorSite.Bottom, 4U)]
    [InlineData(ShapeKind.Rectangle, ConnectorSite.Right, 3U)]
    public void A_sheet_connector_names_the_site_of_its_shape_and_comes_back(ShapeKind kind, ConnectorSite site, uint index)
    {
        var stream = Book(kind, site, ConnectorSite.Left);

        Assert.Equal(index, Attribute(Part(stream, "drawing1.xml"), "stCxn", "idx"));
        var connector = Connector(stream);
        Assert.Equal(new ConnectorEndpoint("a", site), connector.Start);
        Assert.Equal(new ConnectorEndpoint("b", ConnectorSite.Left), connector.End);
    }

    [Fact]
    public void A_sheet_connector_below_its_shapes_stays_glued()
    {
        var connector = Connector(Book(ShapeKind.Ellipse, ConnectorSite.Automatic, ConnectorSite.Top, connectorFirst: true));

        Assert.Equal(new ConnectorEndpoint("a"), connector.Start);
        Assert.Equal(new ConnectorEndpoint("b", ConnectorSite.Top), connector.End);
    }

    [Fact]
    public void A_sheet_connector_finds_a_picture_by_its_own_number()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        sheet.Objects.Add(new PlacedObject { Id = "a", Content = new ShapeObject { Id = "a", Shape = ShapeKind.Rectangle }, Anchor = new CellAddress(0, 0), Size = Size });
        sheet.Objects.Add(new PlacedObject { Id = "photo", Content = new RasterImageObject { Id = "photo", Data = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="), MediaType = "image/png" }, Anchor = new CellAddress(10, 6), Size = Size });
        sheet.Objects.Add(new SheetConnectors().Connect(sheet, sheet.Objects[0], sheet.Objects[1], "c", ConnectorKind.Straight)!);
        var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);

        Assert.Equal("photo", Connector(stream).End.ObjectId);
    }

    [Theory]
    [InlineData(ShapeKind.Hexagon, ConnectorSite.Right, 0U)]
    [InlineData(ShapeKind.Ellipse, ConnectorSite.Bottom, 4U)]
    [InlineData(ShapeKind.Ellipse, ConnectorSite.Automatic, 6U)]
    public void A_document_connector_names_the_site_of_its_shape_and_comes_back(ShapeKind kind, ConnectorSite site, uint index)
    {
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new ParagraphBlock("p1", "Body") { Marks = [new ObjectMark(0, "a"), new ObjectMark(0, "b"), new ObjectMark(0, "c")] }]);
        foreach (var id in new[] { "a", "b" })
            document.Objects.Add(new AnchoredObject(id, new CharacterAnchor("p1"), new EmbeddedContent(new ShapeObject { Id = "s" + id, Shape = kind }), Size));
        var path = new ShapeOutline([new ShapeFigure([new MoveSegment(new ShapePoint(0, 0)), new LineSegment(new ShapePoint(1, 0))]) { Filled = false }]);
        document.Objects.Add(new AnchoredObject("c", new CharacterAnchor("p1"), new EmbeddedContent(new ConnectorObject { Id = "k", Start = new ConnectorEndpoint("a", site), End = new ConnectorEndpoint("b", ConnectorSite.Left), Path = path }), Size));
        using var stream = new MemoryStream();
        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);

        Assert.Equal(index, Attribute(Part(stream, "word/document.xml"), "stCxn", "idx"));
        stream.Position = 0;
        var read = composer.Reader(DocxFlavour.Document).Read(stream).Value!;
        var connector = read.Objects.All.Select(item => (item.Content as EmbeddedContent)?.Value).OfType<ConnectorObject>().Single();
        Assert.Equal((site, ConnectorSite.Left), (connector.Start.Site, connector.End.Site));
    }
}
