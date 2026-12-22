using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round353GridAutomationTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task The_grid_tells_screen_readers_the_active_cell_and_its_shown_value() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        workbook.Sheets[0].SetValue(new CellAddress(2, 1), CellValue.Number(42));
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var selection = new SheetSelection();
        var grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), selection);
        AutomationProperties.SetName(grid, "Sheet cells");
        var peer = ControlAutomationPeer.CreatePeerForElement(grid);
        var changes = new List<object?>();
        peer.PropertyChanged += (_, e) => { if (e.Property == ValuePatternIdentifiers.ValueProperty) changes.Add(e.NewValue); };

        selection.MoveTo(new CellAddress(2, 1));

        Assert.Equal("Sheet cells", peer.GetName());
        Assert.Equal(AutomationControlType.DataGrid, peer.GetAutomationControlType());
        var value = Assert.IsAssignableFrom<IValueProvider>(peer).Value;
        Assert.EndsWith("!B3: 42", value, StringComparison.Ordinal);
        Assert.Equal([value], changes);
    }, TestContext.Current.CancellationToken);
}
