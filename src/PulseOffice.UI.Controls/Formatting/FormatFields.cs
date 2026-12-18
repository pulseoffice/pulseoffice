using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public interface IFormatFields
{
    StackPanel Section();

    Control Number(string labelKey, double value, double minimum, double maximum, Action<double> change, string? unit = null, Action<NumberBox>? created = null);

    Control Check(string labelKey, bool value, Action<bool> change);

    Control Choice(string labelKey, IReadOnlyList<string> optionKeys, int selected, Action<int> change);

    Control Text(string labelKey, string? value, Action<string> change, bool multiline = false);
}

public sealed class FormatFields(ITextCatalog texts, DesignTokens.Metrics metrics, IDialogParts? parts = null) : IFormatFields
{
    private readonly IDialogParts _parts = parts ?? new DialogParts(metrics, null);

    public StackPanel Section() => new() { Spacing = metrics.SpacingSmall };

    public Control Number(string labelKey, double value, double minimum, double maximum, Action<double> change, string? unit = null, Action<NumberBox>? created = null)
    {
        var box = new NumberBox(
            new NumberEntry(new NumericBounds(minimum, maximum), false, System.Globalization.CultureInfo.CurrentCulture),
            double.IsFinite(value) ? value : minimum, metrics, unit, 96);
        Avalonia.Automation.AutomationProperties.SetName(box, texts[labelKey]);
        box.ValueCommitted += (_, current) => change(current);
        box.ValueTyped += (_, typed) => change(typed);
        created?.Invoke(box);
        return _parts.Field(texts[labelKey], box);
    }

    public Control Check(string labelKey, bool value, Action<bool> change)
    {
        var box = new CheckBox { Content = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Words(texts[labelKey]), IsChecked = value, FontSize = metrics.FontSize };
        box.IsCheckedChanged += (_, _) => change(box.IsChecked ?? false);
        return box;
    }

    public Control Choice(string labelKey, IReadOnlyList<string> optionKeys, int selected, Action<int> change)
    {
        var box = new ComboBox
        {
            ItemsSource = optionKeys.Select(key => texts[key]).ToList(),
            SelectedIndex = Math.Max(0, selected),
            FontSize = metrics.FontSize,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Trimmed,
        };
        Avalonia.Automation.AutomationProperties.SetName(box, texts[labelKey]);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0) change(box.SelectedIndex);
        };
        return _parts.Field(texts[labelKey], box);
    }

    public Control Text(string labelKey, string? value, Action<string> change, bool multiline = false)
    {
        var box = new TextBox
        {
            Text = value ?? string.Empty,
            FontSize = metrics.FontSize,
            AcceptsReturn = multiline,
            TextWrapping = multiline ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap,
            MinHeight = multiline ? 56 : 0,
        };
        Avalonia.Automation.AutomationProperties.SetName(box, texts[labelKey]);
        box.TextChanged += (_, _) => change(box.Text ?? string.Empty);
        return _parts.Field(texts[labelKey], box);
    }
}
