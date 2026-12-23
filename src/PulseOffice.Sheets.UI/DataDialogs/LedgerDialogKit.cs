using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed class LedgerDialogKit(ITextCatalog texts, IIconCatalog icons, IHelpTextSplitter splitter,
    PulseOffice.Sheets.Formatting.ISpreadsheetLocale? locale = null, PulseOffice.Sheets.Formatting.ICellInputRecognizer? numbers = null)
{
    private readonly PulseOffice.Sheets.Formatting.ISpreadsheetLocale _locale = locale ?? new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale();
    private readonly PulseOffice.Sheets.Formatting.ICellInputRecognizer _numbers = numbers ?? new PulseOffice.Sheets.Formatting.CellInputRecognizer(locale ?? new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale());

    public string ShowNumber(double value) => value.ToString(_locale.Culture);

    public double? ReadNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var recognized = _numbers.Recognize(text, _locale.Culture).Value;
        return recognized.Kind == PulseOffice.Sheets.Values.ValueKind.Number && double.IsFinite(recognized.AsNumber()) ? recognized.AsNumber() : null;
    }

    public ITextCatalog Texts { get; } = texts;

    public IIconCatalog Icons { get; } = icons;

    public IHelpTextSplitter Splitter { get; } = splitter;

    public string this[string key] => Texts[key];

    public HelpTip Help(string key) => new(Texts[key], Texts, Splitter);

    public IconChoiceGroup Choices(
        string accessibleKey, IEnumerable<(string Key, string Icon, string LabelKey)> choices, int selected = 0,
        bool showLabels = false, int columns = 0) =>
        new([.. choices.Select(choice => new IconChoice(choice.Key, choice.Icon, Texts[choice.LabelKey]))],
            Icons, Texts[accessibleKey], selected, showLabels, columns);

    public Control Icon(string key, double scale = 1) =>
        Icons.Find(key) is { } icon
            ? new IconView(icon, m => m.IconSize * scale) { VerticalAlignment = VerticalAlignment.Center }
            : new Panel().Sized(Panel.WidthProperty, m => m.IconSize * scale);

    public CheckBox Check(string labelKey, bool initial = false) =>
        new() { Content = Texts[labelKey], IsChecked = initial };

    public TextBlock Note(string text = "") => new TextBlock
    {
        Text = text,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    public TextBlock Caption(string key) => new TextBlock
    {
        Text = Texts[key],
        FontWeight = Avalonia.Media.FontWeight.SemiBold,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
}
