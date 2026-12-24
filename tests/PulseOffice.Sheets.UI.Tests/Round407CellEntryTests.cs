using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round407CellEntryTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private sealed class Parts
    {
        public Parts()
        {
            var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
            Engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
            var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
            var status = new PulseOffice.UI.Controls.Services.StatusBarService(
                TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
                new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
            var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
                System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
            var grid = new SheetGridView(Engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
            Writer = new LedgerCellWriter(Workbook, Engine, History, status, texts, new PulseOffice.Shell.DocumentWorkspace(), grid, null, null, null, null);
            for (var row = 0; row < 5; row++) Engine.SetValue(new SheetCell(0, new CellAddress(row, 1)), CellValue.Number(row + 1));
        }

        public Workbook Workbook { get; } = Workbook.CreateDefault();

        public CalculationEngine Engine { get; }

        public UndoStack History { get; } = new();

        public LedgerCellWriter Writer { get; }

        public Worksheet Sheet => Workbook.Sheets[0];

        public CellValue Value(int row, int column) => Engine.GetValue(new SheetCell(0, new CellAddress(row, column)));
    }

    [Fact]
    public Task A_legacy_formula_shows_its_at_and_a_no_op_edit_keeps_its_value() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var address = new CellAddress(1, 4);
        parts.Sheet[address] = new Cell { Formula = "=B1:B4", ImplicitIntersection = true };
        parts.Engine.RecalculateAll();
        var text = parts.Writer.EditableText(parts.Sheet[address], parts.Sheet, address);
        Assert.Equal("=@B1:B4", text);

        parts.Writer.Write(text, address, 0);

        Assert.Equal(2, parts.Value(1, 4).AsNumber());
        Assert.True(parts.Value(2, 4).IsEmpty);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Typing_into_part_of_an_array_is_refused() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var area = new CellRange(new CellAddress(1, 6), new CellAddress(2, 6));
        parts.Engine.SetArrayFormula(new SheetCell(0, area.Start), area, "=B1:B2");

        parts.Writer.Write("7", new CellAddress(2, 6), 0);

        Assert.Equal(area, parts.Sheet[new CellAddress(2, 6)].ArrayFormulaRange);
        Assert.Equal(2, parts.Value(2, 6).AsNumber());
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Array_entry_creates_one_classic_array_over_the_selection_in_one_step() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var area = new CellRange(new CellAddress(0, 5), new CellAddress(2, 5));

        parts.Writer.WriteArray("=B1:B3*2", area, 0);

        Assert.True(parts.Sheet[area.Start].IsArrayAnchor);
        Assert.Equal(area, parts.Sheet[area.End].ArrayFormulaRange);
        Assert.Equal(6, parts.Value(2, 5).AsNumber());
        parts.History.Undo();
        Assert.False(parts.Sheet[area.Start].HasFormula);
    }, TestContext.Current.CancellationToken);
}
