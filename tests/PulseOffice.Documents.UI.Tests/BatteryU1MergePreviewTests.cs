using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.UI.Shell;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class BatteryU1MergePreviewTests
{
    [Fact]
    public void The_preview_keeps_tables_and_merges_the_fields_inside_them()
    {
        using var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        var document = services.GetRequiredService<ITextDocumentFactory>().Create();
        var runs = new[] { new TextRun("«region»") { Field = TextFieldKind.Database, FieldArgument = "region" } };
        var field = new ParagraphBlock(document.NextId("p"), new TextParagraph("«region»") { Runs = runs });
        var cell = new TableCell(new BlockContainer([field]));
        var empty = new TableCell(new BlockContainer([new ParagraphBlock(document.NextId("p"), "")]));
        var table = new TableBlock(document.NextId("t"), [new TableRow([empty, cell])], [Twip.FromPoints(100), Twip.FromPoints(100)]);
        document.Body.Replace([new ParagraphBlock(document.NextId("p"), "Prima riga."), table]);
        var letters = new FolioMergeLetters(new BlockTree(), new MergeValueFormat(), new TextCultures(System.Globalization.CultureInfo.InvariantCulture));

        var blocks = letters.Blocks(document, new MergeData(["region"], [["Nord"]]), 0, 14);

        Assert.Equal(new MergePreviewLine("Prima riga."), blocks[0]);
        var shown = Assert.IsType<MergePreviewTable>(blocks[1]);
        Assert.Equal(["", "Nord"], shown.Rows[0]);
    }
}
