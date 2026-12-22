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

public sealed class FormControlFieldEditor(IChoiceListPopup choices, IFieldTextPopup typing, PulseOffice.Localization.IInterfaceCulture? culture = null) : IFormControlFieldEditor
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
            typed => changed(control with { Value = Typed(kind, control, typed) }));
    }

    private string? Current(FormControlProperties control) =>
        control.Value.SelectedIndices is [var index, ..] && control.Items.ElementAtOrDefault(index) is { } selected ? selected : control.Value.Text;

    private FormControlValue Chosen(FormControlKind kind, FormControlProperties control, string chosen) => control.Value with
    {
        Text = kind == FormControlKind.ListBox ? null : chosen,
        SelectedIndices = control.Items.ToList().IndexOf(chosen) is >= 0 and var index ? [index] : [],
    };

    private CultureInfo Culture => culture?.Culture ?? CultureInfo.CurrentCulture;

    private FormControlValue Typed(FormControlKind kind, FormControlProperties control, string typed)
    {
        var value = control.Value;
        if (typed.Length == 0) return kind is FormControlKind.NumericField or FormControlKind.CurrencyField ? value with { Text = typed, Number = null } : value with { Text = typed };
        return kind switch
        {
            FormControlKind.NumericField or FormControlKind.CurrencyField => Number(control, typed) is { } number
                ? value with { Number = number, Text = Shown(control, number) }
                : value,
            FormControlKind.DateField => DateTime.TryParse(typed, Culture, DateTimeStyles.AllowWhiteSpaces, out var date)
                ? value with { Text = date.ToString("d", Culture) }
                : value,
            FormControlKind.TimeField => DateTime.TryParse(typed, Culture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.NoCurrentDateDefault, out var time)
                ? value with { Text = time.ToString("t", Culture) }
                : value,
            _ => value with { Text = typed },
        };
    }

    private double? Number(FormControlProperties control, string typed)
    {
        var text = control.CurrencySymbol is { Length: > 0 } symbol ? typed.Replace(symbol, string.Empty, StringComparison.Ordinal) : typed;
        if (!double.TryParse(text.Trim(), NumberStyles.Float | NumberStyles.AllowThousands | NumberStyles.AllowCurrencySymbol, Culture, out var number) || !double.IsFinite(number)) return null;
        var rounded = Math.Round(number, Math.Clamp(control.DecimalPlaces, 0, 15), MidpointRounding.AwayFromZero);
        return control.Range is { } range ? Math.Clamp(rounded, range.Lower, range.Upper) : rounded;
    }

    private string Shown(FormControlProperties control, double number) =>
        number.ToString((control.ThousandsSeparator ? "N" : "F") + Math.Clamp(control.DecimalPlaces, 0, 15).ToString(CultureInfo.InvariantCulture), Culture);
}
