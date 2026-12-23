using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round391MergeRecordFieldTests
{
    private const string Namespace = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";

    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static string Begin => "<w:r><w:fldChar w:fldCharType=\"begin\"/></w:r>";

    private static string Separate => "<w:r><w:fldChar w:fldCharType=\"separate\"/></w:r>";

    private static string End => "<w:r><w:fldChar w:fldCharType=\"end\"/></w:r>";

    private static string Code(string text) => $"<w:r><w:instrText xml:space=\"preserve\">{text}</w:instrText></w:r>";

    private static MemoryStream Package(string paragraph, string? company = null)
    {
        var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            package.AddMainDocumentPart().Document = new W.Document($"<w:document {Namespace}><w:body><w:p>{paragraph}</w:p></w:body></w:document>");
            if (company is not null)
            {
                var app = package.AddExtendedFilePropertiesPart();
                app.Properties = new DocumentFormat.OpenXml.ExtendedProperties.Properties(
                    new DocumentFormat.OpenXml.ExtendedProperties.Company(company), new DocumentFormat.OpenXml.ExtendedProperties.Manager("Bianchi"));
                package.PackageProperties.Category = "Offerte";
                package.PackageProperties.ContentStatus = "Bozza";
            }
        }
        stream.Position = 0;
        return stream;
    }

    private TextDocument Read(Stream stream)
    {
        var read = _composer.Reader(DocxFlavour.Document).Read(stream);
        Assert.True(read.Succeeded);
        return read.Value!;
    }

    private static List<TextRun> Fields(TextDocument document) =>
        [.. document.Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Content.Runs).Where(run => run.Field != TextFieldKind.None)];

    private static void AssertRecordFields(TextDocument document)
    {
        var fields = Fields(document);
        Assert.Equal([TextFieldKind.MergeSkipIf, TextFieldKind.MergeNext, TextFieldKind.MergeNextIf, TextFieldKind.MergeRecord, TextFieldKind.MergeSequence],
            fields.Where(run => run.Field != TextFieldKind.Database).Select(run => run.Field));
        Assert.Equal("VIP == \"no\"", fields.Single(run => run.Field == TextFieldKind.MergeSkipIf).FieldArgument);
        Assert.Equal("Importo > 100", fields.Single(run => run.Field == TextFieldKind.MergeNextIf).FieldArgument);
    }

    private MemoryStream Sample() => Package(
        Begin + Code(" SKIPIF ") + Begin + Code(" MERGEFIELD VIP ") + Separate + End + Code(" = \"no\" ") + End
        + Begin + Code(" NEXT ") + End
        + Begin + Code(" MERGEFIELD Nome ") + Separate + "<w:r><w:t>«Nome»</w:t></w:r>" + End
        + Begin + Code(" NEXTIF ") + Begin + Code(" MERGEFIELD Importo ") + Separate + End + Code(" > 100 ") + End
        + Begin + Code(" MERGEREC ") + End
        + Begin + Code(" MERGESEQ ") + End);

    [Fact]
    public void Record_fields_are_read_and_round_trip_through_docx()
    {
        var document = Read(Sample());
        AssertRecordFields(document);

        using var written = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, written).Succeeded);
        written.Position = 0;
        AssertRecordFields(Read(written));
    }

    [Fact]
    public void Record_fields_round_trip_through_odt()
    {
        var document = Read(Sample());

        using var odt = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, odt).Succeeded);
        odt.Position = 0;
        var read = new OdtReader().Read(odt);

        Assert.True(read.Succeeded);
        AssertRecordFields(read.Value!);
    }

    [Fact]
    public void Company_manager_category_and_status_cross_docx_and_odt()
    {
        var document = Read(Package(Begin + Code(" DOCPROPERTY Company ") + End, "ACME Spa"));
        Assert.Equal(("ACME Spa", "Bianchi", "Offerte", "Bozza"), (document.Properties.Company, document.Properties.Manager, document.Properties.Category, document.Properties.ContentStatus));

        using var docx = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, docx).Succeeded);
        docx.Position = 0;
        var again = Read(docx);
        using var odt = new MemoryStream();
        Assert.True(new OdtWriter().Write(again, odt).Succeeded);
        odt.Position = 0;
        var properties = new OdtReader().Read(odt).Value!.Properties;

        Assert.Equal(("ACME Spa", "Bianchi", "Offerte", "Bozza"), (again.Properties.Company, again.Properties.Manager, again.Properties.Category, again.Properties.ContentStatus));
        Assert.Equal(("ACME Spa", "Bianchi", "Offerte", "Bozza"), (properties.Company, properties.Manager, properties.Category, properties.ContentStatus));
        Assert.Empty(properties.Custom);
    }
}
