using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

public sealed class LedgerSheetEvents
{
    private readonly Workbook _workbook;
    private readonly CalculationEngine _engine;
    private readonly Action<Action> _post;
    private readonly Func<int> _activeSheet;
    private readonly HashSet<(Worksheet Sheet, SheetEventKind Kind)> _pending = [];
    private readonly Dictionary<Worksheet, CellAddress> _pendingCells = [];
    private int _running;
    private bool _linked;

    public LedgerSheetEvents(Workbook workbook, CalculationEngine engine, Func<int> activeSheet, Action<Action> post)
    {
        _workbook = workbook ?? throw new ArgumentNullException(nameof(workbook));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _activeSheet = activeSheet ?? throw new ArgumentNullException(nameof(activeSheet));
        _post = post ?? throw new ArgumentNullException(nameof(post));
    }

    public ISheetEventRunner? Runner { get; set; }

    public void Link()
    {
        if (_linked) return;
        _linked = true;
        _workbook.CellContentChanged += OnContentChanged;
        _engine.Recalculated += OnRecalculated;
    }

    public void Unlink()
    {
        if (!_linked) return;
        _linked = false;
        _workbook.CellContentChanged -= OnContentChanged;
        _engine.Recalculated -= OnRecalculated;
    }

    public void SheetSwitched(int from, int to)
    {
        if (from == to) return;
        if (_workbook.Sheets.ElementAtOrDefault(from) is { } left) Queue(left, SheetEventKind.Deactivated, null);
        if (_workbook.Sheets.ElementAtOrDefault(to) is { } entered) Queue(entered, SheetEventKind.Activated, null);
    }

    public void Raise(SheetEventKind kind, CellAddress? cell)
    {
        if (_workbook.Sheets.ElementAtOrDefault(_activeSheet()) is { } sheet) Queue(sheet, kind, cell);
    }

    private void OnContentChanged(Worksheet sheet, CellAddress cell) => Queue(sheet, SheetEventKind.ContentChanged, cell);

    private void OnRecalculated(object? sender, EventArgs e) => Raise(SheetEventKind.Calculated, null);

    private void Queue(Worksheet sheet, SheetEventKind kind, CellAddress? cell)
    {
        if (_running > 0 || Runner is null || sheet.Events.For(kind) is null) return;
        if (!_pending.Add((sheet, kind))) return;
        if (cell is { } address && kind == SheetEventKind.ContentChanged) _pendingCells.TryAdd(sheet, address);
        else if (cell is { } other) _pendingCells[sheet] = other;
        _post(() => _ = RunAsync(sheet, kind));
    }

    private async Task RunAsync(Worksheet sheet, SheetEventKind kind)
    {
        _pending.Remove((sheet, kind));
        CellAddress? cell = _pendingCells.Remove(sheet, out var address) ? address : null;
        if (Runner is not { } runner) return;

        _running++;
        try
        {
            await runner.RaiseAsync(_workbook, sheet, kind, cell).ConfigureAwait(true);
        }
        finally
        {
            _running--;
        }
    }
}
