using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.Foundation.Units;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.ObjectFormatting;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckTableFormatTargetTests
{
    private readonly Presentation _deck = new();
    private readonly UndoStack _history = new();
    private readonly DeckTableFormatTarget _target;

    public DeckTableFormatTargetTests()
    {
        var factory = new SlideFactory();
        _deck.Master = new MasterFactory().CreateStandard(_deck.Theme);
        var slide = factory.Create(_deck.NextId(), _deck.Master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "t1",
            Bounds = new DocumentRect(new Twip(0), new Twip(0), new Twip(4000), new Twip(2000)),
            Content = new DataTableObject
            {
                Id = "t1",
                Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new DataSnapshot
                {
                    Columns = [new DataColumn("A", DataValueKind.Text), new DataColumn("B", DataValueKind.Number)],
                    Rows = [["1", 2.0], ["3", 4.0]],
                },
                Style = new DataTableStyle { HeaderRow = true },
            },
        });
        _deck.AddExisting(slide);
        var texts = new FakeTextCatalog();
        var actions = new DeckActions(_deck, _history, factory, texts);
        var target = new DeckTarget(_deck, actions, () => _deck.Slides[0], () => 0, () => { },
            _ => { }, () => false, () => null, () => [], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null);
        var widths = new ColumnWidths();
        _target = new DeckTableFormatTarget(target, slide, "t1", new FormatEditRounds(), texts,
            new DeckTableFormatServices(new DeckTableCellLayout(), new TableStructure(new TableSpans(), widths), widths, new TableRowMeasure(new EstimatedTableTextExtent())));
    }

    private DataTableObject Table => (DataTableObject)((ObjectElement)_deck.Slides[0].Find("t1")!).Content;

    [Fact]
    public void Row_height_edits_merge_into_one_step_and_rows_insert_as_their_own()
    {
        _target.ChangeTable("rowHeight", new TableFormatValues { RowHeight = 1.5 });
        _target.ChangeTable("rowHeight", new TableFormatValues { RowHeight = 2 });
        Assert.Equal(2, _target.Table.RowHeight);
        Assert.Single(_history.DoneDescriptions);

        _target.Insert(rows: true, count: 2, after: true);
        Assert.Equal(4, Table.Snapshot.Rows.Count);
        Assert.Equal(2, _history.DoneDescriptions.Count);

        _history.Undo();
        _history.Undo();
        Assert.Equal(2, Table.Snapshot.Rows.Count);
        Assert.Empty(Table.Layout.RowHeights);
    }
}
