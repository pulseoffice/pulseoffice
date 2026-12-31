using Avalonia.Automation.Peers;
using PulseOffice.UI.Controls.Accessibility;

namespace PulseOffice.Documents.UI.Editing;

public sealed class FolioAccessibleText : IAccessibleSurface
{
    private readonly FolioEditor _editor;

    public FolioAccessibleText(FolioEditor editor)
    {
        _editor = editor ?? throw new ArgumentNullException(nameof(editor));
        _editor.Changed += (_, _) => AccessibleValueChanged?.Invoke(this, EventArgs.Empty);
    }

    public AutomationControlType AccessibleRole => AutomationControlType.Edit;

    public string AccessibleValue => _editor.HasSelection ? _editor.SelectedText() : _editor.CurrentParagraph().Text;

    public bool AccessibleValueIsFixed => _editor.ReadOnly();

    public event EventHandler? AccessibleValueChanged;
}
