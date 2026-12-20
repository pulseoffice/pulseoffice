using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioTableRowAndMergeTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.Table, DocumentState.DocumentOpen);

    private static CommandDefinition Command(FolioScene scene, string id) =>
        new FolioTableCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), scene.Services.GetRequiredService<FolioTableEditing>(), null!, null!,
            scene.Services.GetRequiredService<IFolioTableLooks>(), new PulseOffice.Document.Tables.TableStylePresets(), null!, null!, null!).GetCommands().Single(command => command.Id.Value == id);

    private static void Run(FolioScene scene, string id) => Command(scene, id).Execute(Context, CancellationToken.None).GetAwaiter().GetResult();

    private static TableBlock Table(FolioScene scene, int rows, int columns)
    {
        scene.Editor.Insert((documents, at) => documents.InsertTable(scene.Document, scene.History, at, rows, columns), "insert-table");
        return scene.Document.Body.Blocks.OfType<TableBlock>().Single();
    }

    private static ParagraphBlock Paragraph(TableBlock table, int row, int column) => table.Cell(row, column).Content.Blocks.OfType<ParagraphBlock>().First();

    private static void Place(FolioScene scene, ParagraphBlock paragraph) =>
        scene.Editor.Select(new DocumentPosition(paragraph.Id, 0), new DocumentPosition(paragraph.Id, 0));

    [Fact]
    public Task Delete_Row_leaves_the_caret_in_the_same_column_of_the_next_row_or_of_the_previous_after_the_last() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var table = Table(scene, 3, 2);
        var next = Paragraph(table, 2, 1);
        Place(scene, Paragraph(table, 1, 1));

        Run(scene, "folio.table.deleteRow");
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(next.Id, scene.Editor.Caret.ParagraphId);

        var previous = Paragraph(table, 0, 1);
        Run(scene, "folio.table.deleteRow");
        Assert.Single(table.Rows);
        Assert.Equal(previous.Id, scene.Editor.Caret.ParagraphId);
    }, CancellationToken.None);

    [Fact]
    public Task Merge_Table_works_from_the_lower_table_and_names_why_it_is_unavailable() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var table = Table(scene, 2, 2);
        Place(scene, Paragraph(table, 0, 0));
        var merge = Command(scene, "folio.table.mergeTable");
        Assert.False(merge.IsEnabled(Context));
        Assert.Equal("folio.table.mergeTable.noNeighbour", merge.UnavailableReasonKeyWhen!(Context));

        var services = scene.Services.GetRequiredService<FolioTableEditing>();
        services.Conversion.SplitTable(scene.Document, scene.History, new TableCellLocation(table, 1, 0, scene.Document.Body), false);
        var tables = scene.Document.Body.Blocks.OfType<TableBlock>().ToList();
        Assert.Equal(2, tables.Count);
        Place(scene, Paragraph(tables[1], 0, 0));

        Assert.True(Command(scene, "folio.table.mergeTable").IsEnabled(Context));
        Assert.Null(Command(scene, "folio.table.mergeTable").UnavailableReasonKeyWhen!(Context));
        Run(scene, "folio.table.mergeTable");
        Assert.Equal(2, scene.Document.Body.Blocks.OfType<TableBlock>().Single().Rows.Count);
    }, CancellationToken.None);
}
