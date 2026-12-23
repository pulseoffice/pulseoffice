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

public sealed class Round386SpilledCellEditTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static CellAddress At(string a1) => CellAddress.TryParseA1(a1, out var address) ? address : throw new ArgumentException(a1);

    [Fact]
    public Task A_spilled_cell_shows_its_anchor_formula_and_a_constant_typed_over_it_is_one_undo_step() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var status = new PulseOffice.UI.Controls.Services.StatusBarService(
            TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
            new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var selection = new SheetSelection();
        var grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), selection);
        var history = new UndoStack();
        var writer = new LedgerCellWriter(workbook, engine, history, status, texts, new PulseOffice.Shell.DocumentWorkspace(), grid, null, null, null, null);
        var sheet = workbook.Sheets[0];
        engine.SetFormula(new SheetCell(0, At("E1")), "=SEQUENCE(3)");
        engine.SetFormula(new SheetCell(0, At("G1")), "=SUM(E1#)");

        Assert.Equal(new SheetCell(0, At("E1")), writer.SpillAnchor(sheet, At("E2")));
        Assert.Equal(writer.EditableText(sheet[At("E1")], sheet, At("E1")), writer.EditableText(sheet[At("E2")], sheet, At("E2")));

        writer.Write("2", At("E2"), 0);
        Assert.True(history.CanUndo);
        Assert.Equal(CellError.Reference, engine.GetValue(new SheetCell(0, At("G1"))).Error);

        history.Undo();
        Assert.Equal(6, engine.GetValue(new SheetCell(0, At("G1"))).AsNumber());
        Assert.NotNull(writer.SpillAnchor(sheet, At("E2")));
    }, TestContext.Current.CancellationToken);
}
