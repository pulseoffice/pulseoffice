using PulseOffice.Document.Commands;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed record NotesTyping(string SlideId, bool EndsInSpace) : IUndoMergeKey
{
    public bool Continues(IUndoMergeKey previous) =>
        previous is NotesTyping earlier && earlier.SlideId == SlideId && !(earlier.EndsInSpace && !EndsInSpace);

    public IUndoMergeKey Join(IUndoMergeKey previous) => this;
}

internal sealed class DeckNotesTyping
{
    private readonly DeckNotesPane _pane;
    private readonly DeckActions _actions;
    private readonly Func<Slide?> _slide;

    public DeckNotesTyping(DeckNotesPane pane, DeckActions actions, Func<Slide?> slide)
    {
        _pane = pane ?? throw new ArgumentNullException(nameof(pane));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _slide = slide ?? throw new ArgumentNullException(nameof(slide));
        pane.Box.TextChanged += (_, _) => Typed();
    }

    public bool Differs(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var shown = _pane.Field.Text;
        var stored = slide.NotesText;
        return !(shown.IsEmpty && stored.IsEmpty) && !shown.Paragraphs.SequenceEqual(stored.Paragraphs);
    }

    private void Typed()
    {
        if (!_pane.Box.IsKeyboardFocusWithin || _slide() is not { } slide || !Differs(slide)) return;
        var plain = _pane.Box.Text ?? string.Empty;
        var caret = Math.Clamp(_pane.Box.CaretIndex, 0, plain.Length);
        _actions.TypeNotes(slide, _pane.Field.Text, new NotesTyping(slide.Id, caret > 0 && char.IsWhiteSpace(plain[caret - 1])));
    }
}
