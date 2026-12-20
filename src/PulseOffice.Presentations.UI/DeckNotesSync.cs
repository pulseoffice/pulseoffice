namespace PulseOffice.Presentations.UI;

internal sealed class DeckNotesSync
{
    private readonly DeckViewState _state;
    private readonly DeckActions _actions;
    private readonly DeckViewOptions _options;

    public DeckNotesSync(DeckViewState state, DeckActions actions, DeckViewOptions options, DeckNotesPane pane)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Pane = pane ?? throw new ArgumentNullException(nameof(pane));
        Pane.Box.LostFocus += (_, _) => Store(_state.Current);
    }

    public DeckNotesPane Pane { get; }

    public void StoreShown()
    {
        if (Pane.IsVisible) Store(_state.Current);
    }

    public void Show(bool shown)
    {
        if (!shown) StoreShown();
        Pane.IsVisible = shown;
        Refresh();
    }

    public void Refresh()
    {
        if (!Pane.Box.IsKeyboardFocusWithin) Pane.Box.Text = _state.Current?.Notes ?? string.Empty;
    }

    public void Load(Slide slide) => Pane.Box.Text = slide.Notes;

    public void SelectRange(int start, int length)
    {
        if (!_options.NotesPane) _options.ToggleNotesPane();
        var notes = _state.Current?.Notes ?? string.Empty;
        Pane.Box.Text = notes;
        var end = Math.Min(start + length, notes.Length);
        Pane.Box.Focus();
        Pane.Box.SelectionStart = Math.Min(start, end);
        Pane.Box.SelectionEnd = end;
    }

    private void Store(Slide? slide)
    {
        if (slide is not null) _actions.SetNotes(slide, Pane.Box.Text ?? string.Empty);
    }
}
