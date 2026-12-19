using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.ObjectFormatting;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioTableInPlaceTests
{
    private static (FolioScene Scene, TableBlock Table, FolioTableFormatTarget Target) Table()
    {
        var scene = new FolioScene();
        scene.Editor.Insert((documents, at) => documents.InsertTable(scene.Document, scene.History, at, 2, 2), "table");
        var table = scene.Document.Body.Blocks.OfType<TableBlock>().Single();
        var cell = table.Rows[0].Cells[0].Content.Blocks.OfType<ParagraphBlock>().Single();
        scene.Editor.PlaceCaret(new DocumentPosition(cell.Id, 0), false);
        var target = new FolioTableFormatTarget(scene.Editor, scene.Editor.TableAt()!, scene.Services.GetRequiredService<FolioTableEditing>(), new FormatEditRounds());
        return (scene, table, target);
    }

    [Fact]
    public Task Moving_the_caret_to_another_cell_tells_the_format_panel_once() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, _) = Table();
        var source = new FolioFormatSource(scene.Services.GetRequiredService<IActiveFolioContext>(),
            new FolioFormatServices(scene.Services.GetRequiredService<IFolioObjectEditing>(), new FolioObjectDialogs(null!, null!, null!, null!, null!), new FormatEditRounds(), null!)
            {
                Tables = scene.Services.GetRequiredService<FolioTableEditing>(),
            });
        var changes = 0;
        source.Changed += (_, _) => changes++;
        var first = source.Current!.Identity;

        scene.Editor.PlaceCaret(new DocumentPosition(table.Rows[0].Cells[0].Content.Blocks.OfType<ParagraphBlock>().Single().Id, 0), false);
        Assert.Equal(0, changes);
        scene.Editor.PlaceCaret(new DocumentPosition(table.Rows[1].Cells[1].Content.Blocks.OfType<ParagraphBlock>().Single().Id, 0), false);

        Assert.Equal(1, changes);
        Assert.NotEqual(first, source.Current!.Identity);
    }, CancellationToken.None);

    [Fact]
    public Task Several_row_heights_typed_in_one_round_are_one_undo_step() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, target) = Table();
        var steps = scene.History.DoneDescriptions.Count;

        target.ChangeTable("rowHeight", target.Table with { RowHeight = 2, RowHeightAtLeast = false });
        target.ChangeTable("rowHeight", target.Table with { RowHeight = 3 });
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(steps + 1, scene.History.DoneDescriptions.Count);
        Assert.Equal(3, target.Table.RowHeight!.Value, 1);
        Assert.False(table.Rows[0].MinimumHeight);
        scene.History.Undo();
        Assert.Null(table.Rows[0].Height);
    }, CancellationToken.None);

    [Fact]
    public Task Inner_margins_and_direction_reach_the_selected_cell() => FolioScene.Session.Dispatch(() =>
    {
        var (_, table, target) = Table();

        target.ChangeTable("padding.left", target.Table with { Padding = new TableCellPadding(9, 5.7, 0, 0) });
        target.ChangeTable("direction", target.Table with { Direction = 1 });

        Assert.Equal(new CellPadding(0, 0, 9, 5.7), table.Rows[0].Cells[0].Padding);
        Assert.Equal(CellTextDirection.TopToBottom, table.Rows[0].Cells[0].TextDirection);
        Assert.Null(table.Rows[1].Cells[1].Padding);
    }, CancellationToken.None);

    [Fact]
    public Task Inserting_from_the_panel_adds_the_count_in_one_step() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, target) = Table();

        target.Insert(true, 3, true);
        target.Insert(false, 2, false);

        Assert.Equal(5, table.Rows.Count);
        Assert.All(table.Rows, row => Assert.Equal(4, row.Cells.Count));
        scene.History.Undo();
        Assert.All(table.Rows, row => Assert.Equal(2, row.Cells.Count));
        scene.History.Undo();
        Assert.Equal(2, table.Rows.Count);
    }, CancellationToken.None);

    [Fact]
    public Task The_table_edge_appends_a_row_and_a_column() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, _) = Table();
        var canvas = new PulseOffice.Documents.UI.Canvas.FolioTableEdges(scene.Editor, null!, new PulseOffice.UI.Controls.Tables.TableEdgeChrome(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)));

        canvas.Add(table.Id, true);
        canvas.Add(table.Id, false);

        Assert.Equal(3, table.Rows.Count);
        Assert.All(table.Rows, row => Assert.Equal(3, row.Cells.Count));
    }, CancellationToken.None);

    [Fact]
    public Task Dragging_a_row_edge_sets_that_row_height_in_one_undo_step() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, _) = Table();
        var edges = new PulseOffice.Documents.UI.Canvas.FolioTableEdges(scene.Editor, null!, new PulseOffice.UI.Controls.Tables.TableEdgeChrome(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)));
        var steps = scene.History.DoneDescriptions.Count;

        edges.ResizeRow(table.Id, 1, 36);

        Assert.Equal(steps + 1, scene.History.DoneDescriptions.Count);
        Assert.Equal(36, table.Rows[1].Height!.Value.ToPoints(), 1);
        Assert.Null(table.Rows[0].Height);
    }, CancellationToken.None);

    [Fact]
    public Task Dragging_a_column_edge_handle_widens_that_column_in_one_undo_step() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, _) = Table();
        var edges = new PulseOffice.Documents.UI.Canvas.FolioTableEdges(scene.Editor, null!, new PulseOffice.UI.Controls.Tables.TableEdgeChrome(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)));
        var widths = table.Columns.Select(column => column.ToPoints()).ToList();
        var steps = scene.History.DoneDescriptions.Count;

        edges.ResizeColumn(table.Id, 0, 20, widths.Sum());

        Assert.Equal(steps + 1, scene.History.DoneDescriptions.Count);
        Assert.Equal(widths[0] + 20, table.Columns[0].ToPoints(), 1);
    }, CancellationToken.None);

    [Fact]
    public Task Hovering_a_table_style_previews_it_and_leaving_restores_the_table() => FolioScene.Session.Dispatch(() =>
    {
        var (scene, table, _) = Table();
        var presets = new PulseOffice.Document.Tables.TableStylePresets();
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var commands = new FolioTableCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), scene.Services.GetRequiredService<FolioTableEditing>(), null!, null!,
            scene.Services.GetRequiredService<IFolioTableLooks>(), presets, null!, texts, null!, null, new PulseOffice.UI.Controls.Tables.TableStyleChoices(presets, texts));
        var style = table.StyleName;
        var steps = scene.History.DoneDescriptions.Count;

        commands.PreviewStyle(presets.All[2].Key);
        Assert.NotEqual(style, table.StyleName);
        commands.PreviewStyle(null);

        Assert.Equal(style, table.StyleName);
        Assert.Equal(steps, scene.History.DoneDescriptions.Count);
        Assert.False(scene.History.CanRedo);
    }, CancellationToken.None);
}
