using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round395MergePreviewTests
{
    private static readonly ServiceProvider Services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();

    private static readonly MergeData People = new(["Nome", "VIP"], [["Anna", "si"], ["Luca", "no"], ["Carla", "si"], ["Dario", "si"]]);

    [Fact]
    public void Letter_starts_follow_next_and_skipif_as_the_merge_does()
    {
        var document = Services.GetRequiredService<ITextDocumentFactory>().Create();
        TextRun[] runs =
        [
            new TextRun("x") { Field = TextFieldKind.MergeSkipIf, FieldArgument = "VIP == \"no\"" },
            new TextRun("«Nome»") { Field = TextFieldKind.Database, FieldArgument = "Nome" },
            new TextRun("n") { Field = TextFieldKind.MergeNext },
            new TextRun("«Nome»") { Field = TextFieldKind.Database, FieldArgument = "Nome" },
        ];
        document.Body.Replace([new ParagraphBlock(document.NextId("p"), new TextParagraph(string.Concat(runs.Select(run => run.Text))).WithRuns(runs))]);
        var engine = Services.GetRequiredService<IMailMergeEngine>();

        var starts = engine.Starts(document, People, [0, 1, 2, 3]);

        Assert.Equal([0, 2], starts);
        Assert.Equal(engine.Letters(document, People, [0, 1, 2, 3]).Select(letter => letter.Row), starts);
    }
}
