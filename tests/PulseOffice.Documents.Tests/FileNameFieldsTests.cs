using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class FileNameFieldsTests
{
    private readonly ServiceProvider _services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();

    [Fact]
    public void Naming_the_document_rewrites_file_name_fields_in_the_footer()
    {
        var document = _services.GetRequiredService<ITextDocumentFactory>().Create();
        var footer = document.Styles.Page.All.First().Footer.Default;
        footer.Replace([new ParagraphBlock(document.NextId("p"), new TextParagraph("…") { Runs = [new TextRun("…") { Field = TextFieldKind.FileName }] })]);
        var names = _services.GetRequiredService<IFileNameFields>();

        names.Name(document, "report.odt");
        Assert.Equal("report.odt", footer.Blocks.OfType<ParagraphBlock>().Single().Text);

        names.Name(document, "report.docx");
        Assert.Equal("report.docx", footer.Blocks.OfType<ParagraphBlock>().Single().Text);
        Assert.Equal("report.docx", document.FileName);
    }
}
