using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using PulseOffice.Document.Forms;
using PulseOffice.UI.Controls.Lists;

namespace PulseOffice.UI.Controls.Forms;

public interface IFormControlFieldEditor
{
    bool Edits(FormControlKind kind, FormControlProperties control);

    void Edit(Control host, Rect anchor, FormControlKind kind, FormControlProperties control, Action<FormControlProperties> changed);
}

public sealed class FormControlFieldEditor(IChoiceListPopup choices, IFieldTextPopup typing) : IFormControlFieldEditor
{
    private readonly FormControlKind[] _typed =
    [
        FormControlKind.TextBox, FormControlKind.FormattedField, FormControlKind.DateField, FormControlKind.TimeField,
        FormControlKind.NumericField, FormControlKind.CurrencyField, FormControlKind.PatternField,
    ];

    public bool Edits(FormControlKind kind, FormControlProperties control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return kind == FormControlKind.ComboBox || (kind == FormControlKind.ListBox && control.Dropdown) || _typed.Contains(kind);
    }

    public void Edit(Control host, Rect anchor, FormControlKind kind, FormControlProperties control, Action<FormControlProperties> changed)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(changed);
        if (!control.Enabled || control.ReadOnly || !Edits(kind, control)) return;
        if (kind == FormControlKind.ListBox || (kind == FormControlKind.ComboBox && control.Items.Count > 0))
        {
            choices.Show(host, anchor, control.Items, Current(control), chosen => changed(control with { Value = Chosen(kind, control, chosen) }));
            return;
        }
        typing.Show(host, anchor, new FieldText(control.Value.Text ?? string.Empty, control.MultiLine, control.MaxTextLength, control.PasswordCharacter),
            typed => changed(control with { Value = Typed(kind, control.Value, typed) }));
    }

    private string? Current(FormControlProperties control) =>
        control.Value.SelectedIndices is [var index, ..] && control.Items.ElementAtOrDefault(index) is { } selected ? selected : control.Value.Text;

    private FormControlValue Chosen(FormControlKind kind, FormControlProperties control, string chosen) => control.Value with
    {
        Text = kind == FormControlKind.ListBox ? null : chosen,
        SelectedIndices = control.Items.ToList().IndexOf(chosen) is >= 0 and var index ? [index] : [],
    };

    private FormControlValue Typed(FormControlKind kind, FormControlValue value, string typed)
    {
        if (kind is not (FormControlKind.NumericField or FormControlKind.CurrencyField)) return value with { Text = typed };
        if (typed.Length == 0) return value with { Text = typed, Number = null };
        return double.TryParse(typed, NumberStyles.Float | NumberStyles.AllowThousands | NumberStyles.AllowCurrencySymbol, CultureInfo.CurrentCulture, out var number)
            ? value with { Text = typed, Number = number }
            : value with { Text = typed };
    }
}
