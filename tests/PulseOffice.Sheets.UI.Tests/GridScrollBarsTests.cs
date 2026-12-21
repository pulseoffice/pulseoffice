using Avalonia;
using Avalonia.Controls;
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

        Assert.Equal(new Vector(70, 110), parts.Grid.ScrollPosition);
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
}
