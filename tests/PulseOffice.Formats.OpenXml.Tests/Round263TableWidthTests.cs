using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round263TableWidthTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static TextDocument Sample(double? percent, bool auto)
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        var row = new TableRow([new TableCell(new BlockContainer([new ParagraphBlock(document.NextId("p"), "a")]))]);
        document.Body.Insert(0, new TableBlock(document.NextId("t"), [row], [Twip.FromCentimeters(4)]) { WidthPercent = percent, AutoWidth = auto });
        return document;
    }

    private static TableBlock Through(TextDocument document, ITextDocumentWriter writer, ITextDocumentReader reader)
    {
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        return reader.Read(stream).Value!.Body.Blocks.OfType<TableBlock>().Single();
    }

    [Fact]
    public void A_percent_width_crosses_docx()
    {
        var table = Through(Sample(80, false), _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document));

        Assert.Equal(80, table.WidthPercent);
    }

    [Fact]
    public void A_percent_width_crosses_odt()
    {
        var table = Through(Sample(62.5, false), new OdtWriter(), new OdtReader());

        Assert.Equal(62.5, table.WidthPercent);
    }

    [Fact]
    public void An_automatic_width_crosses_both_formats()
    {
        Assert.True(Through(Sample(null, true), _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)).AutoWidth);
        Assert.True(Through(Sample(null, true), new OdtWriter(), new OdtReader()).AutoWidth);
    }

    private static TextDocument Equal()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        TableCell Cell(string text) => new(new BlockContainer([new ParagraphBlock(document.NextId("p"), text)]));
        var rows = new List<TableRow>
        {
            new([Cell("A heading long enough to want more room than its column"), Cell("b"), Cell("c")]),
            new([Cell("1"), Cell("2"), Cell("3")]),
        };
        var width = Twip.FromCentimeters(5);
        document.Body.Insert(0, new TableBlock(document.NextId("t"), rows, [width, width, width]));
        return document;
    }

    [Fact]
    public void Fixed_equal_columns_stay_fixed_and_equal_through_both_formats()
    {
        foreach (var table in new[]
        {
            Through(Equal(), _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)),
            Through(Equal(), new OdtWriter(), new OdtReader()),
        })
        {
            Assert.False(table.AutoWidth);
            Assert.Equal([Twip.FromCentimeters(5), Twip.FromCentimeters(5), Twip.FromCentimeters(5)], table.Columns);
        }
    }

    [Fact]
    public void Word_tables_with_stated_cell_widths_are_not_autofit_and_a_fixed_layout_never_is()
    {
        var reader = _composer.Reader(DocxFlavour.Document);
        TableBlock Read(string properties, string cellWidth)
        {
            using var stream = new MemoryStream();
            using (var package = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            {
                var main = package.AddMainDocumentPart();
                main.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(new DocumentFormat.OpenXml.Wordprocessing.Body());
                main.Document.Body!.InnerXml =
                    $"<w:tbl xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:tblPr>{properties}</w:tblPr><w:tblGrid><w:gridCol w:w=\"2835\"/><w:gridCol w:w=\"2835\"/></w:tblGrid>"
                    + $"<w:tr><w:tc><w:tcPr>{cellWidth}</w:tcPr><w:p/></w:tc><w:tc><w:tcPr>{cellWidth}</w:tcPr><w:p/></w:tc></w:tr></w:tbl><w:p xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"/>";
            }
            stream.Position = 0;
            return reader.Read(stream).Value!.Body.Blocks.OfType<TableBlock>().Single();
        }

        Assert.False(Read("<w:tblW w:w=\"0\" w:type=\"auto\"/>", "<w:tcW w:w=\"2835\" w:type=\"dxa\"/>").AutoWidth);
        Assert.False(Read("<w:tblW w:w=\"0\" w:type=\"auto\"/><w:tblLayout w:type=\"fixed\"/>", "<w:tcW w:w=\"0\" w:type=\"auto\"/>").AutoWidth);
        Assert.True(Read("<w:tblW w:w=\"0\" w:type=\"auto\"/>", "<w:tcW w:w=\"0\" w:type=\"auto\"/>").AutoWidth);
    }
}
