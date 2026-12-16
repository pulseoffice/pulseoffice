using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class IssueFiveFillToTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private sealed class Parts
    {
        public Parts()
        {
            var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
            var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
            var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
            var status = new PulseOffice.UI.Controls.Services.StatusBarService(
                TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
                new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
            var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
                System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
            var selection = Selection = new SheetSelection();
            var grid = Grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), selection);
            var writer = new LedgerCellWriter(Workbook, engine, History, status, texts, new PulseOffice.Shell.DocumentWorkspace(), grid,
                null, null, null, null);
            Operations = new LedgerCellOperations(Workbook, engine, grid, selection, History, status, texts, writer, new PulseOffice.Sheets.UI.Outline.OutlineGutter());
            Options = new LedgerFillOptions(grid, Operations, texts, new PulseOffice.UI.Icons.CompositeIconCatalog([new PulseOffice.UI.Icons.IconCatalog(), new PulseOffice.UI.Icons.CellIcons()]));
        }

        public SheetGridView Grid { get; }

        public SheetSelection Selection { get; }

        public Workbook Workbook { get; } = Workbook.CreateDefault();

        public UndoStack History { get; } = new();

        public LedgerCellOperations Operations { get; }

        public LedgerFillOptions Options { get; }

        public Worksheet Sheet => Workbook.Sheets[0];

        public double[] Column(int rows) => [.. Enumerable.Range(0, rows).Select(row => Sheet.GetValue(new CellAddress(row, 0)).AsNumber())];
    }

    [Fact]
    public Task Alt_down_on_a_filter_header_opens_the_column_filter_popup() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        parts.Sheet.AutoFilter.Activate(new CellRange(CellAddress.First, new CellAddress(4, 2)));
        SheetGridView.FilterButtonRequest? opened = null;
        CellAddress? choices = null;
        parts.Grid.FilterRequested += (_, request) => opened = request;
        parts.Grid.ChoicesRequested += (_, address) => choices = address;
        var selection = parts.Selection;

        selection.MoveTo(new CellAddress(0, 1));
        parts.Grid.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Down, KeyModifiers = Avalonia.Input.KeyModifiers.Alt });
        Assert.Equal(1, opened?.Column);
        Assert.Null(choices);

        selection.MoveTo(new CellAddress(2, 1));
        parts.Grid.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Down, KeyModifiers = Avalonia.Input.KeyModifiers.Alt });
        Assert.Equal(new CellAddress(2, 1), choices);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Fill_to_extends_the_last_fill_to_the_chosen_cell_in_one_undo_step() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        parts.Sheet.SetValue(CellAddress.First, CellValue.Number(1));
        parts.Sheet.SetValue(new CellAddress(1, 0), CellValue.Number(2));
        var source = new CellRange(CellAddress.First, new CellAddress(1, 0));
        parts.Operations.ApplyFill(new SheetGridView.FillRequest(source, new CellRange(CellAddress.First, new CellAddress(3, 0))) { Mode = FillMode.Series });
        var requested = false;
        parts.Options.FillToRequested += (_, _) => requested = true;

        Assert.True(parts.Options.Choose(parts.Options.Labels.Count - 1));
        Assert.True(requested);
        Assert.True(parts.Operations.FillTo(new CellAddress(5, 0)));

        Assert.Equal([1, 2, 3, 4, 5, 6], parts.Column(6));
        parts.History.Undo();
        Assert.Equal([1, 2, 0, 0, 0, 0], parts.Column(6));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void The_reach_follows_the_side_of_the_target()
    {
        var source = new CellRange(new CellAddress(2, 2), new CellAddress(3, 3));

        Assert.Equal(new CellRange(new CellAddress(2, 2), new CellAddress(9, 3)), FillReach.Toward(source, new CellAddress(9, 2)));
        Assert.Equal(new CellRange(new CellAddress(0, 2), new CellAddress(3, 3)), FillReach.Toward(source, new CellAddress(0, 5)));
        Assert.Equal(new CellRange(new CellAddress(2, 2), new CellAddress(3, 7)), FillReach.Toward(source, new CellAddress(3, 7)));
        Assert.Equal(new CellRange(new CellAddress(2, 0), new CellAddress(3, 3)), FillReach.Toward(source, new CellAddress(2, 0)));
        Assert.Null(FillReach.Toward(source, new CellAddress(3, 3)));
    }
}
