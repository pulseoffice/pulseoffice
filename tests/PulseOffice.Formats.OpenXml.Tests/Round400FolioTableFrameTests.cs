using System.IO.Compression;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using Xunit;
using A = DocumentFormat.OpenXml.Drawing;
using W = DocumentFormat.OpenXml.Wordprocessing;
using WPS = DocumentFormat.OpenXml.Office2010.Word.DrawingShape;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round400FolioTableFrameTests
{
    private static readonly XNamespace Loext = "urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0";
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Tabled(TableProperties direct, CellTextDirection direction = CellTextDirection.Horizontal)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var cell = new TableCell(new BlockContainer([new ParagraphBlock(document.NextId("p"), "Vert", DefaultStyleNames.Standard)])) { TextDirection = direction };
        document.Body.Insert(0, new TableBlock(document.NextId("t"), [new TableRow([cell])], [Twip.FromCentimeters(4)]) { Direct = direct });
        return document;
    }

    private MemoryStream Written(TextDocument document, ITextDocumentWriter writer)
    {
        var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    private TextDocument Read(Stream stream, ITextDocumentReader reader)
    {
        var read = reader.Read(stream);
        Assert.True(read.Succeeded);
        return read.Value!;
    }

    private TableBlock TableOf(TextDocument document) => document.Body.Blocks.OfType<TableBlock>().Single();

    [Fact]
    public void Docx_table_margins_keep_four_sides_and_missing_sides_take_word_defaults()
    {
        var asymmetric = new TableProperties { CellPadding = 15, VerticalCellPadding = 0, EndCellPadding = 3, BottomCellPadding = 5 };
        using var stream = Written(Tabled(asymmetric), _composer.Writer(DocxFlavour.Document));
        using (var package = WordprocessingDocument.Open(stream, true))
        {
            var margins = package.MainDocumentPart!.Document!.Body!.Descendants<W.TableCellMarginDefault>().Single();
            Assert.Equal("100", margins.GetFirstChild<W.BottomMargin>()!.Width!.Value);
            Assert.Equal((short)60, margins.GetFirstChild<W.TableCellRightMargin>()!.Width!.Value);
            margins.GetFirstChild<W.BottomMargin>()!.Remove();
            margins.GetFirstChild<W.TableCellRightMargin>()!.Remove();
            margins.GetFirstChild<W.TopMargin>()!.Width = "200";
        }
        stream.Position = 0;

        var sides = TableOf(Read(stream, _composer.Reader(DocxFlavour.Document))).Direct.DefaultCellPadding(0);

        Assert.Equal(new CellPadding(10, 0, 15, 5.4), sides);
    }

    [Fact]
    public void Odt_keeps_four_sided_table_margins()
    {
        var asymmetric = new TableProperties { CellPadding = 15, VerticalCellPadding = 0, EndCellPadding = 3, BottomCellPadding = 5 };
        using var stream = Written(Tabled(asymmetric), new OdtWriter());

        Assert.Equal(new CellPadding(0, 5, 15, 3), TableOf(Read(stream, new OdtReader())).Direct.DefaultCellPadding(0));
    }

    [Fact]
    public void Odt_bottom_to_top_cell_carries_the_other_suite_writing_mode_and_reads_it_alone()
    {
        using var stream = Written(Tabled(TableProperties.None, CellTextDirection.BottomToTop), new OdtWriter());
        var copy = new MemoryStream();
        stream.CopyTo(copy);
        using (var zip = new ZipArchive(copy, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry("content.xml")!;
            XDocument content;
            using (var read = entry.Open()) content = XDocument.Load(read);
            var properties = content.Descendants().Single(element => element.Attribute(Loext + "writing-mode")?.Value == "bt-lr");
            properties.Attributes().Where(attribute => attribute.Name.LocalName is "rotation-angle" or "text-direction").Remove();
            entry.Delete();
            using var write = zip.CreateEntry("content.xml").Open();
            content.Save(write);
        }
        copy.Position = 0;

        Assert.Equal(CellTextDirection.BottomToTop, TableOf(Read(copy, new OdtReader())).Cell(0, 0).TextDirection);
    }

    [Fact]
    public void Docx_text_frame_writes_the_frame_style_border_and_padding()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Insert(0, new ParagraphBlock(document.NextId("p"), "Testo", DefaultStyleNames.Standard));
        document.Objects.Add(new AnchoredObject("frame1", new PageAnchor(1), new TextBoxContent(new BlockContainer([new ParagraphBlock("frame1-p", "Box", DefaultStyleNames.Standard)])),
            new DocumentSize(Twip.FromCentimeters(5), Twip.FromCentimeters(2))) { StyleName = DefaultStyleNames.Frame });
        using var stream = Written(document, _composer.Writer(DocxFlavour.Document));
        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var shape = package.MainDocumentPart!.Document!.Body!.Descendants<WPS.WordprocessingShape>().Single();
            Assert.Null(shape.GetFirstChild<WPS.ShapeProperties>()!.GetFirstChild<A.Outline>()!.GetFirstChild<A.NoFill>());
            Assert.Equal(4 * 12700, shape.GetFirstChild<WPS.TextBodyProperties>()!.LeftInset!.Value);
        }
        stream.Position = 0;

        var look = ((TextBoxContent)Read(stream, _composer.Reader(DocxFlavour.Document)).Objects.All.Single().Content).Look!;

        Assert.Equal(0.5, look.BorderWidth!.Value, 2);
        Assert.Equal(4, look.Padding!.Value, 2);
    }
}
