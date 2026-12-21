namespace PulseOffice.Document.Forms;

public interface IFormFocusOrder
{
    FormControlObject? First(IReadOnlyList<FormControlObject> controls);
}

public sealed class FormFocusOrder(IFormControlCatalog catalog) : IFormFocusOrder
{
    public FormControlObject? First(IReadOnlyList<FormControlObject> controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return controls
            .Where(control => control.Properties is { Enabled: true, Visible: true, TabStop: true } && catalog.Describe(control.ControlKind).TakesFocus)
            .OrderBy(control => control.Properties.TabIndex)
            .FirstOrDefault();
    }
}
