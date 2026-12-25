using PulseOffice.Foundation.Text;
using PulseOffice.Document.Commands;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ListPanelModel : IDisposable
{
    private readonly SearchFolding _folding = new();

    private readonly IListPanelSource _source;
    private UndoStack? _history;
    private IReadOnlyList<ListPanelRow> _all = [];
    private string _search = string.Empty;
    private bool _attached;
    private bool _stale;
    private IReadOnlyList<ListPanelRow> _rows = [];

    public ListPanelModel(IListPanelSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        Reload();
    }

    public event EventHandler? Refreshed;

    public event EventHandler? ActionsChanged;

    public IListPanelSource Source => _source;

    public IReadOnlyList<ListPanelRow> Rows
    {
        get
        {
            if (_stale) Reload();
            return _rows;
        }
        private set => _rows = value;
    }

    private string? _selectedKey;

    public string? SelectedKey
    {
        get
        {
            if (_stale) Reload();
            return _selectedKey;
        }
        private set => _selectedKey = value;
    }

    public ListPanelRow? Selected => Rows.FirstOrDefault(row => row.Key == SelectedKey);

    public int SelectedIndex => Selected is { } row ? IndexOf(row) : -1;

    public string Search
    {
        get => _search;
        set
        {
            var text = value ?? string.Empty;
            if (text == _search) return;
            _search = text;
            Filter();
        }
    }

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _source.Changed += OnSourceChanged;
        _source.ActionsChanged += OnActionsChanged;
        Watch();
        Reload();
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _source.Changed -= OnSourceChanged;
        _source.ActionsChanged -= OnActionsChanged;
        Unwatch();
    }

    public void Dispose() => Detach();

    public void Select(int index) => SelectedKey = index >= 0 && index < Rows.Count ? Rows[index].Key : null;

    public void Select(string? key) => SelectedKey = key is not null && Rows.Any(row => row.Key == key) ? key : null;

    public bool CanAct(string action)
    {
        var definition = _source.Actions.FirstOrDefault(candidate => candidate.Key == action);
        if (action == ListPanelActions.GoTo) return Selected is { CanGoTo: true };
        if (definition is null) return false;
        if (definition.NeedsRow && Selected is null) return false;
        return _source.CanAct(action, Selected);
    }

    public async Task<bool> ActAsync(string action, CancellationToken ct)
    {
        if (!CanAct(action)) return false;
        if (action == ListPanelActions.GoTo)
        {
            _source.GoTo(Selected!);
            return true;
        }
        await _source.ActAsync(action, Selected, ct).ConfigureAwait(true);
        Reload();
        return true;
    }

    public void Reload()
    {
        _stale = false;
        _all = _source.Rows();
        Filter();
    }

    private int IndexOf(ListPanelRow row)
    {
        for (var index = 0; index < Rows.Count; index++)
            if (Rows[index].Key == row.Key) return index;
        return -1;
    }

    private void Filter()
    {
        var previous = SelectedIndex;
        var query = _folding.Query(_search);
        Rows = _search.Length == 0
            ? _all
            : [.. _all.Where(row => Matches(query, row.Title) || Matches(query, row.Detail) || Matches(query, row.Group))];
        if (SelectedKey is null || Rows.All(row => row.Key != SelectedKey))
            SelectedKey = Rows.Count == 0 ? null : Rows[Math.Clamp(previous, 0, Rows.Count - 1)].Key;
        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    private static bool Matches(ISearchQuery query, string? text) => text is not null && query.Finds(text);

    private void OnSourceChanged(object? sender, EventArgs e)
    {
        Watch();
        Reload();
    }

    private void OnHistory(object? sender, EventArgs e)
    {
        if (_stale) return;
        _stale = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_stale && _attached) Reload();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void OnActionsChanged(object? sender, EventArgs e) => ActionsChanged?.Invoke(this, EventArgs.Empty);

    private void Watch()
    {
        if (ReferenceEquals(_history, _source.History)) return;
        Unwatch();
        _history = _source.History;
        if (_history is null) return;
        _history.Changed += OnHistory;
        _history.ChangedOutsideHistory += OnHistory;
    }

    private void Unwatch()
    {
        if (_history is null) return;
        _history.Changed -= OnHistory;
        _history.ChangedOutsideHistory -= OnHistory;
        _history = null;
    }
}
