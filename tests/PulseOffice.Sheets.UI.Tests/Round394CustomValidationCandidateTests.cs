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

public sealed class Round394CustomValidationCandidateTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static CellAddress At(string a1) => CellAddress.TryParseA1(a1, out var address) ? address : throw new ArgumentException(a1);

    [Fact]
    public Task A_custom_rule_on_its_own_cell_judges_the_typed_value_and_fill_alike() => Session.Dispatch(() =>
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
        var grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
        var history = new UndoStack();
        var writer = new LedgerCellWriter(workbook, engine, history, status, texts, new PulseOffice.Shell.DocumentWorkspace(), grid, new DataValidator(), null, null, null);
        var sheet = workbook.Sheets[0];
        Assert.True(CellRange.TryParseA1("G1:G5", out var range));
        sheet.Validations.Add(new DataValidation { Range = range, Kind = ValidationKind.Custom, FirstFormula = "MOD(G1;2)=0", Alert = ValidationAlert.Stop });

        writer.Write("3", At("G1"), 0);
        Assert.True(sheet[At("G1")].Value.IsEmpty);

        writer.Write("4", At("G1"), 0);
        Assert.Equal(4, sheet[At("G1")].Value.AsNumber());

        Assert.False(writer.WriteValidated(new SheetCell(0, At("G2")), sheet[At("G2")] with { Value = CellValue.Number(5) }));
        Assert.True(sheet[At("G2")].Value.IsEmpty);
        Assert.True(writer.WriteValidated(new SheetCell(0, At("G2")), sheet[At("G2")] with { Value = CellValue.Number(6) }));
        Assert.Equal(6, sheet[At("G2")].Value.AsNumber());
    }, TestContext.Current.CancellationToken);
}
