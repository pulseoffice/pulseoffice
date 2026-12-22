using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GridScrollBarsTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private sealed class Parts
    {
        public Parts(double height = 400)
        {
            var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
            var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
            var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
                System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
            Grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
            Bars = new GridScrollBars(Grid, Grid, new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));
            Window = new Window { Width = 600, Height = height, Content = Bars.Host };
            Window.Show();
            Bars.Follow();
        }

        public Workbook Workbook { get; } = Workbook.CreateDefault();

        public SheetGridView Grid { get; }

        public GridScrollBars Bars { get; }

        public Window Window { get; }
    }

    [Fact]
    public Task Both_bars_stand_at_the_edges_of_an_empty_sheet_and_scroll_it() => Session.Dispatch(() =>
    {
        var parts = new Parts();

        Assert.True(Grid.GetColumn(parts.Bars.Vertical) > Grid.GetColumn(parts.Grid));
        Assert.True(Grid.GetRow(parts.Bars.Horizontal) > Grid.GetRow(parts.Grid));
        Assert.All(new[] { parts.Bars.Vertical, parts.Bars.Horizontal }, bar => Assert.True(bar.Maximum > 0 && !bar.AllowAutoHide));

        parts.Bars.Vertical.Value = 110;
        parts.Bars.Horizontal.Value = 70;

        Assert.Equal(new Vector(80, 100), parts.Grid.ScrollPosition);
        Assert.Equal(parts.Grid.ScrollPosition, new Vector(parts.Bars.Horizontal.Value, parts.Bars.Vertical.Value));
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task The_bars_follow_the_grid_and_the_used_cells() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var before = parts.Bars.Vertical.Maximum;

        parts.Grid.ScrollPosition = new Vector(0, 66);
        Assert.Equal(66, parts.Bars.Vertical.Value);

        parts.Workbook.Sheets[0].SetValue(new CellAddress(500, 0), PulseOffice.Sheets.Values.CellValue.Number(1));
        parts.Bars.Follow();
        Assert.True(parts.Bars.Vertical.Maximum > before * 3);
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_tall_window_still_scrolls_and_the_wheel_does_not_jump_back() => Session.Dispatch(() =>
    {
        var parts = new Parts(height: 1500);
        Assert.True(parts.Bars.Vertical.Maximum > 1000);

        parts.Grid.EnsureVisible(new CellAddress(5000, 0));
        var far = parts.Grid.ScrollPosition.Y;
        parts.Grid.ScrollPosition += new Vector(0, -66);

        Assert.Equal(far - 66, parts.Grid.ScrollPosition.Y, 3);
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_right_to_left_sheet_has_the_vertical_bar_on_the_left() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        parts.Workbook.Sheets[0].RightToLeft = true;
        parts.Bars.Follow();

        Assert.True(Grid.GetColumn(parts.Bars.Vertical) < Grid.GetColumn(parts.Grid));
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Arrows_and_page_clicks_go_on_past_the_end_of_the_bar() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var bar = parts.Bars.Vertical;
        bar.Value = bar.Maximum;
        var end = parts.Grid.ScrollPosition.Y;

        var small = bar.SmallChange;
        var large = bar.LargeChange;

        Click(parts, bar, ScrollEventType.SmallIncrement, small);
        Click(parts, bar, ScrollEventType.LargeIncrement, large);

        var reached = parts.Grid.ScrollPosition.Y;
        const double rowHeight = 20;
        Assert.InRange(reached, end + small + large - rowHeight, end + small + large);
        Assert.Equal(0, reached % rowHeight, 3);
        Assert.Equal(parts.Grid.ScrollPosition.Y, bar.Value, 3);
        Assert.True(bar.Maximum >= bar.Value);
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task The_wheel_goes_on_past_the_used_area() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var limit = parts.Grid.ScrollLimit.Y;

        parts.Grid.ScrollPosition = new Vector(0, limit + 5000);

        Assert.Equal(limit + 5000, parts.Grid.ScrollPosition.Y, 3);
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Two_more_screens_stay_beyond_the_place_reached_by_dragging() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var bar = parts.Bars.Vertical;

        bar.Value = bar.Maximum;
        parts.Bars.Follow();

        Assert.True(bar.Maximum >= bar.Value + 2 * bar.ViewportSize - 0.5);
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task The_bar_keeps_its_length_while_the_thumb_is_dragged() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var bar = parts.Bars.Vertical;
        var length = bar.Maximum;

        parts.Bars.Scrolled(bar, ScrollEventType.ThumbTrack);
        bar.Value = length;
        Assert.Equal(length, bar.Maximum);

        parts.Bars.Scrolled(bar, ScrollEventType.EndScroll);
        Assert.True(bar.Maximum > length);
        parts.Window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Holding_the_thumb_at_the_end_keeps_scrolling_faster_and_faster() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var bar = parts.Bars.Horizontal;
        parts.Bars.Scrolled(bar, ScrollEventType.ThumbTrack);
        bar.Value = bar.Maximum;
        parts.Bars.Scrolled(bar, ScrollEventType.ThumbTrack);
        var start = parts.Grid.ScrollPosition.X;

        parts.Bars.PushAtEnd();
        var first = parts.Grid.ScrollPosition.X - start;
        for (var tick = 0; tick < 20; tick++) parts.Bars.PushAtEnd();
        var later = parts.Grid.ScrollPosition.X;
        parts.Bars.PushAtEnd();

        Assert.True(first > 0);
        Assert.True(parts.Grid.ScrollPosition.X - later > first);
        Assert.Equal(parts.Grid.ScrollPosition.X, bar.Value, 3);
        Assert.Equal(bar.Maximum, bar.Value, 3);
        parts.Bars.Scrolled(bar, ScrollEventType.EndScroll);
        parts.Window.Close();
    }, CancellationToken.None);

    private static void Click(Parts parts, ScrollBar bar, ScrollEventType kind, double change)
    {
        bar.Value = Math.Min(bar.Value + change, bar.Maximum);
        parts.Bars.Scrolled(bar, kind);
    }
}
