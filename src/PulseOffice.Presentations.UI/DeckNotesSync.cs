using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckNotesSync
{
    private readonly DeckViewState _state;
    private readonly DeckActions _actions;
    private readonly DeckViewOptions _options;
    private readonly IRichTextFormatter _formatter;
    private Slide? _shown;
    private readonly DeckNotesTyping _typing;

    public DeckNotesSync(DeckViewState state, DeckActions actions, DeckViewOptions options, DeckNotesPane pane, IRichTextFormatter formatter)
    {
        _formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Pane = pane ?? throw new ArgumentNullException(nameof(pane));
        _typing = new DeckNotesTyping(pane, actions, () => _shown is { } shown && _state.Deck.Slides.Contains(shown) ? shown : null);
        Pane.Box.LostFocus += (_, _) => Store(_shown);
        Pane.Box.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void OnKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key != Avalonia.Input.Key.Tab || (e.KeyModifiers & ~Avalonia.Input.KeyModifiers.Shift) != 0) return;
        var listed = _formatter.ReadParagraph(Pane.Field.Text, Pane.Field.Selection);
        if (listed.Bullet != true && listed.Numbered != true) return;
        var delta = e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift) ? -1 : 1;
        e.Handled = Format((text, range) => _formatter.Indent(text, range, delta));
    }

    public DeckNotesPane Pane { get; }

    private Action? _followed;

    public void Follow(Action afterRefresh)
    {
        ArgumentNullException.ThrowIfNull(afterRefresh);
        Unfollow();
        _followed = afterRefresh;
        _state.Deck.NotesChanged += OnNotesChanged;
    }

    public void Unfollow()
    {
        _state.Deck.NotesChanged -= OnNotesChanged;
        _followed = null;
    }

    private void OnNotesChanged(object? sender, EventArgs e)
    {
        Refresh();
        _followed?.Invoke();
    }

    public bool IsActive => Pane.IsActive;

    public void StoreShown()
    {
        if (Pane.IsVisible) Store(_shown);
    }

    public void Show(bool shown)
    {
        if (!shown) StoreShown();
        Pane.IsVisible = shown;
        Refresh();
    }

    public void Refresh()
    {
        if (_state.Current is not { } slide) return;
        if (!Pane.Box.IsKeyboardFocusWithin) Load(slide);
        else if (ReferenceEquals(slide, _shown) && _typing.Differs(slide)) Reload(slide);
    }

    public void Load(Slide slide)
    {
        _shown = slide;
        Pane.Load(slide, _state.Deck.ThemeOf(slide));
    }

    private void Reload(Slide slide)
    {
        var caret = Pane.Box.CaretIndex;
        Load(slide);
        Pane.Box.CaretIndex = Math.Clamp(caret, 0, Pane.Box.Text?.Length ?? 0);
    }

    public bool Format(Func<RichText, (int Start, int End)?, RichText> transform)
    {
        if (!Pane.IsActive || _shown is not { } slide) return false;
        Pane.Field.Format(transform);
        Store(slide);
        return true;
    }

    public void SelectRange(int start, int length)
    {
        if (!_options.NotesPane) _options.ToggleNotesPane();
        if (_state.Current is { } slide) Load(slide);
        Pane.Field.Focus(start, start + length);
    }

    private void Store(Slide? slide)
    {
        if (slide is not null && _state.Deck.Slides.Contains(slide)) _actions.SetNotes(slide, Pane.Field.Text);
    }
}
