using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.UI.Shell;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round359MergePreviewConditionTests
{
    [Fact]
    public void The_preview_evaluates_conditional_text_for_each_record()
    {
        using var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        var document = services.GetRequiredService<ITextDocumentFactory>().Create();
        var runs = new[]
        {
            new TextRun("("),
            new TextRun("cliente donna") { Field = TextFieldKind.ConditionalText, FieldArgument = "Sesso == \"M\"", FieldDetail = new FieldDetail { WhenTrue = "cliente", WhenFalse = "cliente donna" } },
            new TextRun(")"),
        };
        document.Body.Replace([new ParagraphBlock(document.NextId("p"), new TextParagraph("(cliente donna)") { Runs = runs })]);
        var letters = new FolioMergeLetters(new BlockTree(), services.GetRequiredService<IMailMergeEngine>());
        var data = new MergeData(["Sesso"], [["M"], ["F"]]);

        Assert.Equal(new MergePreviewLine("(cliente)"), letters.Blocks(document, data, 0, 0, 14)[0]);
        Assert.Equal(new MergePreviewLine("(cliente donna)"), letters.Blocks(document, data, 1, 1, 14)[0]);
    }
}
