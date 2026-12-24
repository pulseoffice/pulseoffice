using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round414GridAccessibleValueTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task The_grid_value_writes_the_sheet_separator_of_the_formula_convention() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Name = "Q 1";
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var evaluator = new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>());
        var continental = new SheetGridView(engine, presenter, evaluator, new SheetSelection());
        var english = new SheetGridView(engine, presenter, evaluator, new SheetSelection()) { SheetSeparator = () => '!' };

        Assert.Equal("'Q 1'.A1", continental.AccessibleValue);
        Assert.Equal("'Q 1'!A1", english.AccessibleValue);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
