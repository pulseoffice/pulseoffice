using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Printing;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class QueueGapsLedgerGridTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly ServiceProvider Provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();

    private static readonly PulseOffice.Sheets.Formatting.CellPresenter Presenter = new(new PulseOffice.Sheets.Formatting.NumberFormatter(
        System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));

    private static (SheetGridView Grid, Avalonia.Controls.Window Window) Show(Workbook workbook)
    {
        var engine = Provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var grid = new SheetGridView(engine, Presenter, new ConditionalFormattingEvaluator(Provider.GetRequiredService<Evaluator>()), new SheetSelection());
        var window = new Avalonia.Controls.Window { Width = 800, Height = 600, Content = grid };
        window.Show();
        return (grid, window);
    }

    [Fact]
    public void Automatic_breaks_follow_the_page_and_leave_out_the_manual_ones()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        for (var row = 0; row < 200; row++) sheet[new CellAddress(row, 0)] = sheet[new CellAddress(row, 0)] with { Value = CellValue.Number(row) };
        var breaks = new SheetAutomaticPageBreaks(new SheetPrintOptionsFactory(), Presenter, new PulseOffice.Printing.HeaderFooterFields());

        var automatic = breaks.Of(workbook, sheet);
        Assert.NotEmpty(automatic.Rows);
        Assert.Empty(automatic.Columns);

        var first = automatic.Rows.Min();
        sheet.RowBreaks.Add(first);
        Assert.DoesNotContain(first, breaks.Of(workbook, sheet).Rows);
    }

    [Fact]
    public Task Dragging_a_manual_page_break_reports_the_move() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].RowBreaks.Add(5);
        var (grid, window) = Show(workbook);
        grid.ShowPageBreaks = true;
        SheetGridView.PageBreakMove? moved = null;
        grid.PageBreakMoved += (_, move) => moved = move;

        var from = grid.CellBounds(new CellAddress(5, 2));
        var to = grid.CellBounds(new CellAddress(8, 2));
        window.MouseDown(new Point(from.Center.X, from.Y), MouseButton.Left);
        window.MouseMove(new Point(from.Center.X, to.Y + 2));
        window.MouseUp(new Point(from.Center.X, to.Y + 2), MouseButton.Left);

        Assert.Equal(new SheetGridView.PageBreakMove(true, 5, 8, true), moved);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Shift_click_adds_and_removes_objects_from_the_selection() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1));
        var first = new PlacedObject { Id = "A", Anchor = new CellAddress(1, 1), Size = size, Content = new ShapeObject { Id = "A", Shape = ShapeKind.Rectangle } };
        var second = new PlacedObject { Id = "B", Anchor = new CellAddress(10, 1), Size = size, Content = new ShapeObject { Id = "B", Shape = ShapeKind.Rectangle } };
        workbook.Sheets[0].Objects.Add(first);
        workbook.Sheets[0].Objects.Add(second);
        var (grid, window) = Show(workbook);
        Point Inside(CellAddress address) => grid.CellBounds(address).TopLeft + new Point(10, 8);

        window.MouseDown(Inside(first.Anchor), MouseButton.Left);
        window.MouseUp(Inside(first.Anchor), MouseButton.Left);
        window.MouseDown(Inside(second.Anchor), MouseButton.Left, RawInputModifiers.Shift);
        window.MouseUp(Inside(second.Anchor), MouseButton.Left, RawInputModifiers.Shift);
        Assert.Equal(["A", "B"], grid.SelectedObjects.Select(placed => placed.Id));

        window.MouseDown(Inside(second.Anchor), MouseButton.Left, RawInputModifiers.Shift);
        window.MouseUp(Inside(second.Anchor), MouseButton.Left, RawInputModifiers.Shift);
        Assert.Equal(["A"], grid.SelectedObjects.Select(placed => placed.Id));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Shown_notes_without_a_box_stack_and_a_double_click_asks_to_edit() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var comments = workbook.Sheets[0].Comments;
        comments[new CellAddress(1, 1)] = new CellComment { Text = "first", IsAlwaysVisible = true };
        comments[new CellAddress(2, 1)] = new CellComment { Text = "second", IsAlwaysVisible = true };
        var (grid, window) = Show(workbook);

        var upper = grid.NoteBounds(new CellAddress(1, 1))!.Value;
        var lower = grid.NoteBounds(new CellAddress(2, 1))!.Value;
        Assert.False(upper.Intersects(lower));
        Assert.True(lower.Y >= upper.Bottom);

        CellAddress? asked = null;
        grid.NoteEditRequested += (_, address) => asked = address;
        var inside = lower.Center;
        window.MouseDown(inside, MouseButton.Left);
        window.MouseUp(inside, MouseButton.Left);
        window.MouseDown(inside, MouseButton.Left);
        window.MouseUp(inside, MouseButton.Left);
        Assert.Equal(new CellAddress(2, 1), asked);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Automatic_page_breaks_are_dropped_when_the_sheet_changes_without_a_refresh() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        for (var row = 0; row < 120; row++) sheet[new CellAddress(row, 0)] = sheet[new CellAddress(row, 0)] with { Value = CellValue.Number(row) };
        var (grid, window) = Show(workbook);
        grid.ShowPageBreaks = true;
        window.CaptureRenderedFrame();
        Assert.NotEmpty(grid.AutomaticPageBreaks.Rows);

        sheet.Layout.SetRowHeight(3, Twip.FromPoints(200));
        Assert.Empty(grid.AutomaticPageBreaks.Rows);

        window.CaptureRenderedFrame();
        Assert.NotEmpty(grid.AutomaticPageBreaks.Rows);
        sheet[new CellAddress(300, 0)] = sheet[new CellAddress(300, 0)] with { Value = CellValue.Number(1) };
        Assert.Empty(grid.AutomaticPageBreaks.Rows);
        window.Close();
    }, CancellationToken.None);
}
