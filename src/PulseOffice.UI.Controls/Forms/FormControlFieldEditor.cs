using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using PulseOffice.Document.Forms;
using PulseOffice.UI.Controls.Lists;

namespace PulseOffice.UI.Controls.Forms;

public interface IFormControlFieldEditor
{
    bool Edits(FormControlKind kind);

    void Edit(Control host, Rect anchor, FormControlKind kind, FormControlProperties control, Action<FormControlProperties> changed);
}

public sealed class FormControlFieldEditor(IChoiceListPopup choices, IChoiceListPopup typing) : IFormControlFieldEditor
{
    private readonly FormControlKind[] _typed =
    [
        FormControlKind.TextBox, FormControlKind.FormattedField, FormControlKind.DateField, FormControlKind.TimeField,
        FormControlKind.NumericField, FormControlKind.CurrencyField, FormControlKind.PatternField,
    ];

    public bool Edits(FormControlKind kind) => kind == FormControlKind.ComboBox || _typed.Contains(kind);

    public void Edit(Control host, Rect anchor, FormControlKind kind, FormControlProperties control, Action<FormControlProperties> changed)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(changed);
        if (!control.Enabled || control.ReadOnly || !Edits(kind)) return;
        var current = control.Value.Text;
        if (kind == FormControlKind.ComboBox && control.Items.Count > 0)
        {
            choices.Show(host, anchor, control.Items, current, chosen => changed(control with
            {
                Value = control.Value with { Text = chosen, SelectedIndices = IndexOf(control.Items, chosen) is >= 0 and var index ? [index] : [] },
            }));
            return;
        }
        typing.Show(host, anchor, [], null, typed => changed(control with { Value = Typed(kind, control.Value, typed) }));
        if (typing is ChoiceListPopup { SearchBox: { } box })
        {
            box.Text = current ?? string.Empty;
            box.SelectAll();
        }
    }

    private FormControlValue Typed(FormControlKind kind, FormControlValue value, string typed) =>
        kind is FormControlKind.NumericField or FormControlKind.CurrencyField
            && double.TryParse(typed, NumberStyles.Float | NumberStyles.AllowThousands | NumberStyles.AllowCurrencySymbol, CultureInfo.CurrentCulture, out var number)
            ? value with { Text = typed, Number = number }
            : value with { Text = typed };

    private int IndexOf(IReadOnlyList<string> items, string chosen)
    {
        for (var index = 0; index < items.Count; index++)
            if (string.Equals(items[index], chosen, StringComparison.Ordinal)) return index;
        return -1;
    }
}
