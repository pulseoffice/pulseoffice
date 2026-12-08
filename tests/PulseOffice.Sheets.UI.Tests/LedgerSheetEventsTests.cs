using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class LedgerSheetEventsTests
{
    private readonly Workbook _workbook = Workbook.CreateDefault();
    private readonly List<Action> _posted = [];
    private readonly Recording _runner = new();
    private readonly CalculationEngine _engine;
    private readonly LedgerSheetEvents _events;

    public LedgerSheetEventsTests()
    {
        _engine = new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<ICalculationEngineFactory>().Create(_workbook);
        _events = new LedgerSheetEvents(_workbook, _engine, () => 0, _posted.Add) { Runner = _runner };
        _events.Link();
    }

    private void Drain()
    {
        while (_posted.Count > 0)
        {
            var next = _posted[0];
            _posted.RemoveAt(0);
            next();
        }
    }

    [Fact]
    public void Bound_content_change_runs_its_macro_once_for_a_burst_of_edits()
    {
        _workbook.Sheets[0].Events.Bind(SheetEventKind.ContentChanged, "OnChange");

        _engine.SetValue(new SheetCell(0, new CellAddress(0, 0)), CellValue.Number(1));
        _engine.SetValue(new SheetCell(0, new CellAddress(1, 0)), CellValue.Number(2));
        Drain();

        var call = Assert.Single(_runner.Calls);
        Assert.Equal(SheetEventKind.ContentChanged, call.Kind);
        Assert.Equal(new CellAddress(0, 0), call.Cell);
    }

    [Fact]
    public void Unbound_events_run_nothing_and_selection_and_clicks_reach_the_runner()
    {
        _events.Raise(SheetEventKind.DoubleClicked, new CellAddress(2, 2));
        Drain();
        Assert.Empty(_runner.Calls);

        _workbook.Sheets[0].Events.Bind(SheetEventKind.DoubleClicked, "Dbl");
        _workbook.Sheets[0].Events.Bind(SheetEventKind.SelectionChanged, "Sel");
        _events.Raise(SheetEventKind.DoubleClicked, new CellAddress(2, 2));
        _events.Raise(SheetEventKind.SelectionChanged, new CellAddress(3, 3));
        Drain();

        Assert.Equal([SheetEventKind.DoubleClicked, SheetEventKind.SelectionChanged], _runner.Calls.Select(call => call.Kind));
    }

    [Fact]
    public void Switching_sheets_deactivates_the_old_and_activates_the_new()
    {
        var second = _workbook.AddSheet("Two");
        _workbook.Sheets[0].Events.Bind(SheetEventKind.Deactivated, "Left");
        second.Events.Bind(SheetEventKind.Activated, "Entered");

        _events.SheetSwitched(0, 1);
        Drain();

        Assert.Equal([(_workbook.Sheets[0].Name, SheetEventKind.Deactivated), ("Two", SheetEventKind.Activated)],
            _runner.Calls.Select(call => (call.Sheet.Name, call.Kind)));
    }

    [Fact]
    public void Changes_made_by_the_running_macro_do_not_raise_it_again()
    {
        _workbook.Sheets[0].Events.Bind(SheetEventKind.ContentChanged, "OnChange");
        _runner.During = () => _engine.SetValue(new SheetCell(0, new CellAddress(5, 5)), CellValue.Number(9));

        _engine.SetValue(new SheetCell(0, new CellAddress(0, 0)), CellValue.Number(1));
        Drain();

        Assert.Single(_runner.Calls);
    }

    private sealed class Recording : ISheetEventRunner
    {
        public List<(Worksheet Sheet, SheetEventKind Kind, CellAddress? Cell)> Calls { get; } = [];

        public Action? During { get; set; }

        public Task RaiseAsync(Workbook workbook, Worksheet sheet, SheetEventKind kind, CellAddress? cell, CancellationToken ct = default)
        {
            Calls.Add((sheet, kind, cell));
            During?.Invoke();
            return Task.CompletedTask;
        }
    }
}
