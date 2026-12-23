using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Revisions;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round383ReviewRowTextTests
{
    [Fact]
    public Task ATrackedDeletedRowIsDescribedWithItsDeletedText() => FolioScene.Session.Dispatch(() =>
    {
        var table = new TableBlock("t",
        [
            new TableRow([Cell("a1", "Keep1"), Cell("a2", "Keep2")]),
            new TableRow([Cell("b1", "OldRow1"), Cell("b2", "OldRow2")]),
        ], [new Twip(1440), new Twip(1440)]);
        var scene = new FolioScene(document => document.Body.Replace([table, new ParagraphBlock("end", string.Empty)]));
        var tables = scene.Services.GetRequiredService<ITableEditing>();
        scene.Document.Changes.IsRecording = true;

        tables.DeleteRow(scene.Document, scene.History, tables.Locate(scene.Document, "b1")!);

        var change = table.Rows[1].ChangeId;
        Assert.NotNull(change);
        var rows = scene.Services.GetRequiredService<ITrackedRows>().Of(scene.Document, change!);
        var described = scene.Services.GetRequiredService<IFolioReviewText>().Rows(scene.Document, rows);
        Assert.Contains("OldRow1", described, StringComparison.Ordinal);
        Assert.Contains("OldRow2", described, StringComparison.Ordinal);
    }, CancellationToken.None);

    private static TableCell Cell(string id, string text) => new(new BlockContainer([new ParagraphBlock(id, text)]));
}
