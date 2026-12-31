using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public interface ISheetCopyMarquee
{
    bool IsShown { get; }

    void Mark(Workbook workbook, Worksheet sheet, IReadOnlyList<CellRange> areas);

    void Clear();

    IReadOnlyList<CellRange> AreasOn(Workbook workbook, int sheetIndex);

    void Follow(PulseOffice.Document.Commands.UndoStack history);

    IDisposable Pasting();

    event EventHandler? Changed;
}

public sealed class SheetCopyMarquee(Func<PulseOffice.Exchange.IObjectExchange>? exchange = null, PulseOffice.Shell.IAppActivations? activations = null) : ISheetCopyMarquee
{
    private bool _watching;

    private bool _listening;

    private bool _markedSincePublish;

    private int _pasting;

    private (WeakReference<Workbook> Workbook, WeakReference<Worksheet> Sheet, IReadOnlyList<CellRange> Areas)? _marked;

    public event EventHandler? Changed;

    public bool IsShown => _marked is not null;

    public void Mark(Workbook workbook, Worksheet sheet, IReadOnlyList<CellRange> areas)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        Listen();
        _marked = (new WeakReference<Workbook>(workbook), new WeakReference<Worksheet>(sheet), areas);
        _markedSincePublish = true;
        Watch(true);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Watch(bool on)
    {
        if (activations is null || exchange is null || _watching == on) return;
        _watching = on;
        if (on) activations.Activated += OnActivated;
        else activations.Activated -= OnActivated;
    }

    private async void OnActivated(object? sender, EventArgs e)
    {
        if (exchange is null || _marked is null) return;
        try
        {
            if (!await exchange().HoldsLastAsync().ConfigureAwait(true)) Clear();
        }
        catch (Exception failure) when (failure is InvalidOperationException or System.Runtime.InteropServices.ExternalException or IOException)
        {
        }
    }

    private void Listen()
    {
        if (_listening || exchange is null) return;
        _listening = true;
        exchange().Published += (_, _) =>
        {
            if (!_markedSincePublish) Clear();
            _markedSincePublish = false;
        };
    }

    public void Clear()
    {
        if (_marked is null) return;
        _marked = null;
        Watch(false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Follow(PulseOffice.Document.Commands.UndoStack history)
    {
        ArgumentNullException.ThrowIfNull(history);
        history.Changed += (_, _) =>
        {
            if (_pasting == 0) Clear();
        };
    }

    public IDisposable Pasting()
    {
        _pasting++;
        return new PasteScope(this);
    }

    private sealed class PasteScope(SheetCopyMarquee owner) : IDisposable
    {
        private bool _ended;

        public void Dispose()
        {
            if (_ended) return;
            _ended = true;
            owner._pasting--;
        }
    }

    public IReadOnlyList<CellRange> AreasOn(Workbook workbook, int sheetIndex)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (_marked is not { } marked
            || !marked.Workbook.TryGetTarget(out var owner) || !ReferenceEquals(owner, workbook)
            || !marked.Sheet.TryGetTarget(out var sheet)
            || sheetIndex < 0 || sheetIndex >= workbook.Sheets.Count || !ReferenceEquals(workbook.Sheets[sheetIndex], sheet))
            return [];
        return marked.Areas;
    }
}
