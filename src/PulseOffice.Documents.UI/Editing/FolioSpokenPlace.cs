using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioSpokenPlace
{
    bool HasMoved(FolioEditor editor);
}

public sealed class FolioSpokenPlace(IFolioCaretSpeech speech) : IFolioSpokenPlace
{
    private Reading? _last;

    public bool HasMoved(FolioEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        var place = speech.Place(editor);
        var now = new Reading(
            editor.SelectedObjectId,
            editor.Caret.ParagraphId,
            editor.CurrentParagraph().Text,
            editor.HasSelection ? editor.Selection : null,
            place?.Page ?? 0,
            place?.Line ?? 0);
        var before = _last;
        _last = now;
        if (before is null || before.Object != now.Object || before.Paragraph != now.Paragraph || !Equals(before.Selection, now.Selection)) return true;
        return before.Text == now.Text && (before.Page, before.Line) != (now.Page, now.Line);
    }

    private sealed record Reading(string? Object, string Paragraph, string Text, object? Selection, int Page, int Line);
}
