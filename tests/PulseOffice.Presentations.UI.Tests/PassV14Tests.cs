using System.Globalization;
using Avalonia;
using PulseOffice.Data.UI;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class PassV14Tests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static readonly TableEditModel Model = new();

    private static readonly string[] Content = ["documentazione", "a", "two words and incomprehensibilities", "Donaudampfschifffahrtsgesellschaft 12345678901234567890"];

    [Fact]
    public Task No_character_of_a_shape_is_lost_however_narrow_the_shape() => Session.Dispatch(() =>
    {
        var typesetter = new TextBlockTypesetter(new Theme { Name = "t" }, new ListLabels(), new RunText());
        foreach (var width in new[] { 20.0, 60, 140 })
            foreach (var content in Content)
            {
                var lines = typesetter.Typeset([new TextParagraph(content)], new TextFrameArea(new Rect(0, 0, width, 400), 0.05), default, 1);
                var pieces = lines.SelectMany(line => line.Segments).OrderBy(segment => segment.Start).ToList();

                Assert.Equal(0, pieces[0].Start);
                Assert.Equal(content.Length, pieces[^1].End);
                for (var index = 1; index < pieces.Count; index++) Assert.Equal(pieces[index - 1].End, pieces[index].Start);
                Assert.All(pieces, piece => Assert.Same(Avalonia.Media.TextTrimming.None, piece.Text.Trimming));
                Assert.All(pieces, piece => Assert.True(piece.Text.Width <= width + 1));
            }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_row_grows_until_its_wrapped_cell_fits_and_other_rows_keep_their_height() => Session.Dispatch(() =>
    {
        var table = Table("one long sentence that cannot stay on a single line of this column", "b");
        var heights = new TableRowFit().Heights(table, 80, CultureInfo.InvariantCulture);

        Assert.True(heights[0] > TableMetrics.RowHeight(table, 0) * 2);
        Assert.Equal(TableMetrics.RowHeight(table, 1), heights[1]);
        Assert.Same(table, new TableRowFit().Fitted(table, 4000, CultureInfo.InvariantCulture));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Every_thumbnail_lays_the_slide_out_at_the_same_full_size()
    {
        var plans = new[] { 64.0, 210, 960 }.Select(width => new UniformSlideRendering().Plan(SlideSize.Widescreen, new Rect(5, 5, width, width * 9 / 16))).ToList();

        Assert.Single(plans.Select(plan => plan.Full).Distinct());
        Assert.All(plans, plan => Assert.True(plan.Full.Width > 900));
        Assert.Equal(new Point(5, 5), plans[0].Transform.Transform(default));
    }

    [Fact]
    public void A_comment_marker_leaves_the_text_and_the_other_markers_free()
    {
        var slide = new Rect(0, 0, 900, 500);
        var text = new Rect(90, 90, 300, 60);

        var placed = new SlideCommentMarkers().Place([new Point(100, 100), new Point(100, 100), new Point(895, 495)], [text], slide);

        Assert.All(placed, marker => Assert.False(marker.Intersects(text)));
        Assert.False(placed[0].Intersects(placed[1]));
        Assert.All(placed, marker => Assert.True(slide.Contains(marker)));
    }

    [Fact]
    public void The_outline_numbers_titles_only()
    {
        var titles = new OutlineTitles().Of("First\n\tbody\n    more\nSecond\n\n");

        Assert.Equal(["First", "Second", "", ""], titles.Select(title => "First\n\tbody\n    more\nSecond\n\n".Substring(title.Start, title.Length)));
        Assert.Equal([1, 2, 3, 4], titles.Select(title => title.Number));
    }

    [Fact]
    public void An_editor_without_header_names_shows_no_header_row()
    {
        var texts = new FakeTextCatalog();
        var plain = new TableEditorSheet(Table("a", "b"), texts, Model);
        plain.Select(new TableCellRef(TableCellFormat.HeaderRow, 0));

        Assert.False(plain.ShowsHeader);
        Assert.Equal(0, plain.Active.Row);
        Assert.True(new TableEditorSheet(Table("a", "b") with { Style = new DataTableStyle { HeaderRow = true } }, texts, Model).ShowsHeader);
    }

    [Fact]
    public void Leaving_the_stage_ends_glue_points_point_editing_and_the_pen()
    {
        foreach (var start in new Action<DeckDrawingState>[] { state => state.ToggleGluePoints(), state => state.ToggleEditingPoints(), state => state.Choose(DeckPen.Curve, false) })
        {
            var state = new DeckDrawingState();
            start(state);
            Assert.True(state.Active);
            state.Leave();
            Assert.False(state.Active || state.GluePoints || state.EditingPoints || state.Pen != DeckPen.None);
        }
    }

    private static DataTableObject Table(params string[] cells) => new()
    {
        Id = "t",
        Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
        Snapshot = new DataSnapshot { Columns = [new DataColumn(string.Empty, DataValueKind.Text)], Rows = [.. cells.Select(cell => new object?[] { cell })] },
        Style = new DataTableStyle { HeaderRow = false, FontSize = 12 },
    };
}
