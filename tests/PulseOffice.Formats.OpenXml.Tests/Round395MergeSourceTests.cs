using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round395MergeSourceTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static TextDocument Labels(string path)
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        TextRun[] runs = [new TextRun("«Nome»") { Field = TextFieldKind.Database, FieldArgument = "Nome" }];
        document.Body.Replace([new ParagraphBlock(document.NextId("p"), new TextParagraph("«Nome»") { Runs = runs })]);
        document.MergeSource = new MailMergeSource(path, string.Empty, MergeCommandType.Table) { Kind = MergeDocumentKind.Labels };
        return document;
    }

    private MemoryStream Docx(TextDocument document)
    {
        var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData("/data/dati.csv", "textFile")]
    [InlineData("/data/dati.xlsx", "spreadsheet")]
    public void A_file_source_is_saved_as_a_file_with_its_document_type(string path, string dataType)
    {
        using var stream = Docx(Labels(path));
        using (var package = WordprocessingDocument.Open(stream, false))
        {
            var merge = package.MainDocumentPart!.DocumentSettingsPart!.Settings!.GetFirstChild<W.MailMerge>()!;
            Assert.Equal("mailingLabels", merge.GetFirstChild<W.MainDocumentType>()!.Val!.InnerText);
            Assert.Equal(dataType, merge.GetFirstChild<W.DataType>()!.Val!.InnerText);
            Assert.Equal("SELECT * FROM " + path, merge.GetFirstChild<W.Query>()!.Val!.Value);
            Assert.DoesNotContain("DSN=", merge.GetFirstChild<W.ConnectString>()?.Val?.Value ?? string.Empty, StringComparison.Ordinal);
        }
        stream.Position = 0;

        var source = _composer.Reader(DocxFlavour.Document).Read(stream).Value!.MergeSource!;

        Assert.True(source.IsFile);
        Assert.Equal(path, source.Database);
        Assert.Equal(MergeDocumentKind.Labels, source.Kind);
    }

    [Fact]
    public void The_merge_document_kind_crosses_odt()
    {
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(Labels("/data/dati.csv"), stream).Succeeded);
        stream.Position = 0;

        var source = new OdtReader().Read(stream).Value!.MergeSource!;

        Assert.Equal(MergeDocumentKind.Labels, source.Kind);
        Assert.True(source.IsFile);
    }
}
