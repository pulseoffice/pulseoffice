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

public sealed class Round399TableAutoExpansionTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task Typing_right_below_a_table_grows_it_in_a_separate_undo_step() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var history = new UndoStack();
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var status = new PulseOffice.UI.Controls.Services.StatusBarService(
            TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
            new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
        var writer = new LedgerCellWriter(workbook, engine, history, status, texts, new PulseOffice.Shell.DocumentWorkspace(), grid, null, null, null, null);
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Name"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("a"));
        workbook.DatabaseRanges.Define(new DatabaseRange { Name = "T", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(1, 0)) });

        writer.Write("b", new CellAddress(2, 0), 0);

        Assert.Equal(new CellRange(CellAddress.First, new CellAddress(2, 0)), workbook.DatabaseRanges.Find("T")!.Range);
        history.Undo();
        Assert.Equal(new CellRange(CellAddress.First, new CellAddress(1, 0)), workbook.DatabaseRanges.Find("T")!.Range);
        Assert.Equal("b", sheet.GetValue(new CellAddress(2, 0)).AsText());
    }, TestContext.Current.CancellationToken);
}
