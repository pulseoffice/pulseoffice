using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.UI.Editing;

public sealed class FolioFormatBrush(FolioEditor editor)
{
    public FormatSample? Sample { get; private set; }

    public bool Sticky { get; private set; }

    public event EventHandler? Changed;

    public void Arm(FormatSample? sample, bool sticky = false)
    {
        Sample = sample;
        Sticky = sample is not null && sticky;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Paint()
    {
        if (Sample is not { } sample) return false;
        var collapsed = !editor.HasSelection;
        var range = collapsed ? editor.CharacterRange() : editor.Selection;
        if (!Sticky) Arm(null);
        if (editor.RefusesEdit(range)) return false;
        return editor.Change(() => editor.Services.Brush.Paint(editor.Document, editor.History, range, sample, collapsed));
    }
}
