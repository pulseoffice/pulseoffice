using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round379OdtColumnsTests
{
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";

    [Fact]
    public void Uneven_columns_are_written_without_a_gap_and_with_widths_that_include_their_spacing()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        var page = document.Styles.Page.Find(document.InitialPageStyle)!;
        page.Columns = new SectionColumns(2, new Twip(500)) { Spans = [new ColumnSpan(new Twip(2500), new Twip(500)), new ColumnSpan(new Twip(6000), Twip.Zero)] };
        var text = page.Width.Value - page.BoundMargins.Left.Value - page.Margins.Right.Value;

        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;
        XElement columns;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        using (var styles = zip.GetEntry("styles.xml")!.Open())
            columns = XDocument.Load(styles).Descendants(Style + "columns").Single();
        var widths = columns.Elements(Style + "column").Select(column => int.Parse(((string)column.Attribute(Style + "rel-width")!).TrimEnd('*'))).ToList();

        Assert.Null(columns.Attribute(Fo + "column-gap"));
        Assert.InRange(widths.Sum(), text - 2, text + 2);
        stream.Position = 0;
        var reread = new OdtReader().Read(stream).Value!;
        var read = reread.Styles.Page.Find(reread.InitialPageStyle)!.Columns;
        Assert.InRange(read.Spans[1].Width.Value * 2500, read.Spans[0].Width.Value * 6000 - 20000, read.Spans[0].Width.Value * 6000 + 20000);
        Assert.Equal(500, read.Spans[0].Gap.Value);
    }

    [Fact]
    public void A_paragraph_left_out_of_line_numbering_crosses_odt()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.LineNumbering = new LineNumbering(1);
        document.Body.Add(new ParagraphBlock(document.NextId("p"), new PulseOffice.Text.Rich.TextParagraph("title") { NumberLines = false }));

        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;
        var read = new OdtReader().Read(stream).Value!;

        Assert.False(read.Body.Blocks.OfType<ParagraphBlock>().Single(paragraph => paragraph.Content.Text == "title").Content.NumberLines);
    }
}
