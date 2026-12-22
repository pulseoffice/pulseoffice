using PulseOffice.Document.Commands;

namespace PulseOffice.UI.Controls.Exchange;

public sealed record PasteOption(string Label, string Description, Func<bool> Apply);

public interface IPasteOptionsOffer
{
    IReadOnlyList<PasteOption> Options { get; }

    int Chosen { get; }

    bool IsOffered { get; }

    UndoStack? History { get; }

    event EventHandler? Changed;

    Formatting.ObjectPlace? Place { get; }

    void Offer(IReadOnlyList<PasteOption> options, int chosen, Formatting.ObjectPlace? place = null);

    void Offer(IReadOnlyList<PasteOption> options, int chosen, IPastedContentPlace? place);

    bool Choose(int index);

    void Dismiss();
}

public interface IPasteHistorySource
{
    UndoStack? Current { get; }
}

public sealed class PasteOptionsOffer(IPasteHistorySource histories) : IPasteOptionsOffer
{
    private UndoStack? _history;
    private object? _pasted;
    private bool _choosing;

    public IReadOnlyList<PasteOption> Options { get; private set; } = [];

    public int Chosen { get; private set; } = -1;

    public bool IsOffered => Options.Count > 1;

    public UndoStack? History => _history;

    private Func<Formatting.ObjectPlace?>? _locate;

    public Formatting.ObjectPlace? Place => _locate?.Invoke();

    public event EventHandler? Changed;

    public void Offer(IReadOnlyList<PasteOption> options, int chosen, Formatting.ObjectPlace? place = null) =>
        Offer(options, chosen, place is null ? null : () => place);

    public void Offer(IReadOnlyList<PasteOption> options, int chosen, IPastedContentPlace? place) =>
        Offer(options, chosen, place is null ? null : place.Current);

    private void Offer(IReadOnlyList<PasteOption> options, int chosen, Func<Formatting.ObjectPlace?>? locate)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (_choosing) return;
        Follow(histories.Current);
        Options = options;
        Chosen = chosen;
        _locate = locate;
        _pasted = _history?.StatePoint;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Choose(int index)
    {
        if (!IsOffered || index < 0 || index >= Options.Count || _history is not { } history) return false;
        if (index == Chosen) return true;
        if (!ReferenceEquals(history.StatePoint, _pasted) || !history.CanUndo)
        {
            Dismiss();
            return false;
        }

        _choosing = true;
        try
        {
            history.Undo();
            if (!Options[index].Apply())
            {
                Dismiss();
                return false;
            }
        }
        finally
        {
            _choosing = false;
        }

        Chosen = index;
        _pasted = history.StatePoint;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Dismiss()
    {
        if (Options.Count == 0 && _history is null) return;
        Follow(null);
        Options = [];
        Chosen = -1;
        _locate = null;
        _pasted = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Follow(UndoStack? history)
    {
        if (ReferenceEquals(history, _history)) return;
        if (_history is not null) _history.Changed -= OnHistoryChanged;
        _history = history;
        if (history is not null) history.Changed += OnHistoryChanged;
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (_choosing || _history is null || ReferenceEquals(_history.StatePoint, _pasted)) return;
        Dismiss();
    }
}
