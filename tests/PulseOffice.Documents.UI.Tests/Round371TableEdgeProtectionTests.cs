using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Protection;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round371TableEdgeProtectionTests
{
    [Fact]
    public Task Table_edge_actions_change_nothing_in_a_read_only_protected_document() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Editor.Insert((documents, at) => documents.InsertTable(scene.Document, scene.History, at, 2, 2), "table");
        var table = scene.Document.Body.Blocks.OfType<TableBlock>().Single();
        scene.Editor.PlaceCaret(new DocumentPosition(table.Rows[0].Cells[0].Content.Blocks.OfType<ParagraphBlock>().Single().Id, 0), false);
        scene.Document.Protection = new DocumentProtection(DocumentRestriction.ReadOnly, null);
        var edges = new PulseOffice.Documents.UI.Canvas.FolioTableEdges(scene.Editor, null!, new PulseOffice.UI.Controls.Tables.TableEdgeChrome(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)));
        var steps = scene.History.DoneDescriptions.Count;

        edges.Add(table.Id, true);
        edges.Add(table.Id, false);
        edges.ResizeRow(table.Id, 0, 40);
        edges.ResizeColumn(table.Id, 0, 20, 200);

        Assert.Equal(steps, scene.History.DoneDescriptions.Count);
        Assert.Equal(2, scene.Document.Body.Blocks.OfType<TableBlock>().Single().Rows.Count);
        Assert.True(scene.Editor.Cells.TableLocked(table));
    }, CancellationToken.None);
}

public sealed class Round371EditableRegionCueTests
{
    [Fact]
    public Task The_canvas_receives_the_editing_exceptions_it_shades_under_protection() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var services = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<PulseOffice.Documents.UI.Canvas.FolioCanvasServices>(scene.Services);

        Assert.NotNull(services.Exceptions);
    }, CancellationToken.None);
}
