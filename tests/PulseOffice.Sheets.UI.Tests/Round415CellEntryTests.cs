using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round415CellEntryTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly CellPresenter Presenter = new(new NumberFormatter(
        System.Globalization.CultureInfo.GetCultureInfo("it-IT"), serial => new DateTime(1899, 12, 30).AddDays(serial)));

    private sealed class Parts
    {
        public Parts()
        {
            var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
            Engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
            var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian);
            var status = new PulseOffice.UI.Controls.Services.StatusBarService(
                TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
                new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
            var grid = new SheetGridView(Engine, Presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
            Writer = new LedgerCellWriter(Workbook, Engine, History, status, texts, new PulseOffice.Shell.DocumentWorkspace(), grid, null, null, null, null)
            {
                Formulas = provider.GetRequiredService<IFormulaLocalization>(),
            };
            Writer.RetryRequested += (_, retry) => Retries.Add(retry);
        }

        public Workbook Workbook { get; } = Workbook.CreateDefault();

        public CalculationEngine Engine { get; }

        public UndoStack History { get; } = new();

        public LedgerCellWriter Writer { get; }

        public List<SheetCellRetry> Retries { get; } = [];

        public Worksheet Sheet => Workbook.Sheets[0];
    }

    [Fact]
    public Task A_formula_with_an_error_is_not_entered_and_can_be_corrected() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var address = new CellAddress(3, 3);
        parts.Engine.SetValue(new SheetCell(0, address), CellValue.Number(55));

        Assert.False(parts.Writer.Write("=1+*2", address, 0));
        parts.Writer.Fill("=1+*2", [new CellRange(address, new CellAddress(4, 3))], address, 0);
        parts.Writer.WriteArray("=1+*2", new CellRange(address, new CellAddress(4, 3)), 0);

        Assert.Equal(55, parts.Sheet[address].Value.AsNumber());
        Assert.False(parts.Sheet[address].HasFormula);
        Assert.False(parts.History.CanUndo);
        Assert.Equal(3, parts.Retries.Count);
        Assert.All(parts.Retries, retry => Assert.Equal(new SheetCellRetry(new SheetCell(0, address), "=1+*2"), retry));

        Assert.True(parts.Writer.Write("=SOMMA(1;2", address, 0));
        Assert.Equal("=SUM(1;2)", parts.Sheet[address].Formula);
        Assert.True(parts.Writer.Write("=", address, 0));
        Assert.Equal("=", parts.Sheet[address].Value.AsText());
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Every_cell_of_a_classic_array_shows_its_formula_in_braces() => Session.Dispatch(() =>
    {
        var parts = new Parts();
        var area = new CellRange(new CellAddress(0, 2), new CellAddress(1, 2));

        parts.Writer.WriteArray("{=SOMMA(1;2)*{1|2}}", area, 0);

        foreach (var address in area.Cells())
            Assert.Equal("{=SOMMA(1;2)*{1|2}}", parts.Writer.BarText(parts.Sheet[address], parts.Sheet, address));
        Assert.Equal("=SOMMA(1;2)*{1|2}", parts.Writer.EditableText(parts.Sheet[area.End], parts.Sheet, area.End));

        parts.Sheet.SetStyle(area.Start, parts.Workbook.Styles.Intern(parts.Workbook.Styles.Get(0) with { HideFormula = true }));
        parts.Sheet.Protection = new SheetProtection { IsEnabled = true };
        Assert.Empty(parts.Writer.BarText(parts.Sheet[area.End], parts.Sheet, area.End));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void The_filter_list_shows_values_as_the_cells_do_and_leaves_hidden_ones_out()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        var euro = workbook.Styles.Get(0) with { NumberFormatId = workbook.NumberFormats.Register("#,##0.00 \"€\"") };
        for (var row = 0; row < 2; row++) sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Number(1200 + row) };
        sheet.SetStyle(new CellAddress(0, 0), workbook.Styles.Intern(euro));
        sheet.SetStyle(new CellAddress(1, 0), workbook.Styles.Intern(euro with { HideAll = true }));
        sheet.Protection = new SheetProtection { IsEnabled = true };

        var facts = new FilterColumnFactsReader(new FilterValueText(FixedSpreadsheetLocale.Invariant()), new FilterColumnDates(), Presenter)
            .Read(sheet, new CellRange(new CellAddress(0, 0), new CellAddress(1, 0)), 0, false, workbook.Styles, workbook.NumberFormats);

        var value = Assert.Single(facts.Values);
        Assert.Equal(("1200", "1.200,00 €"), (value.Value, value.Shown));
        Assert.Equal(0, facts.Blanks);
    }
}
