using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Charts;

public sealed class ChartEditorFields(ITextCatalog texts, CultureInfo culture, IChartNumberFormats? numbers = null)
{
    private readonly IChartNumberFormats _numbers = numbers ?? new ChartNumberFormats();

    public string ShownCode(string? canonical) => canonical is { Length: > 0 } code ? _numbers.Shown(code, Culture) : string.Empty;

    public string? CanonicalCode(TextBox box) => Cleaned(box) is { } shown ? _numbers.Canonical(shown, Culture) : null;

    public ITextCatalog Texts { get; } = texts ?? throw new ArgumentNullException(nameof(texts));

    public CultureInfo Culture { get; } = culture ?? throw new ArgumentNullException(nameof(culture));

    private readonly PulseOffice.UI.Controls.Text.FittedTextTemplates _fitted = new();

    public Avalonia.Controls.Templates.IDataTemplate Trimmed => _fitted.Trimmed;

    public TextBlock Label(string key)
    {
        var label = _fitted.Words(Texts[key]);
        label.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        return label.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
    }

    public Control Field(string key, Control control) => new StackPanel
    {
        Spacing = 2,
        Children = { Label(key), control },
    };

    public Control Pair(Control first, Control second)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        Grid.SetColumn(second, 1);
        first.VerticalAlignment = VerticalAlignment.Bottom;
        second.VerticalAlignment = VerticalAlignment.Bottom;
        grid.Children.Add(first);
        grid.Children.Add(second);
        return grid;
    }

    public TextBox Number(string nameKey, Action changed)
    {
        var box = new TextBox { PlaceholderText = Texts["chart.scale.automatic"] }.HoldsCode();
        TrimPlaceholder(box);
        box.TextChanged += (_, _) => changed();
        Avalonia.Automation.AutomationProperties.SetName(box, Texts[nameKey]);
        return box;
    }

    public TextBox Text(string nameKey, string placeholderKey, Action changed)
    {
        var box = new TextBox { PlaceholderText = Texts[placeholderKey] };
        TrimPlaceholder(box);
        box.TextChanged += (_, _) => changed();
        Avalonia.Automation.AutomationProperties.SetName(box, Texts[nameKey]);
        return box;
    }

    private static void TrimPlaceholder(TextBox box)
    {
        box.TemplateApplied += (_, e) =>
        {
            if (e.NameScope.Find<TextBlock>("PART_Placeholder") is not { } placeholder)
                return;
            placeholder.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTip.SetTip(box, box.PlaceholderText);
        };
    }

    public string Shown(double? value) => value is { } number ? number.ToString(Culture) : string.Empty;

    public double? Parsed(TextBox box) =>
        double.TryParse((box.Text ?? string.Empty).Trim(), NumberStyles.Float, Culture, out var value) && double.IsFinite(value) ? value : null;

    public string? Cleaned(TextBox box) =>
        string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim();

    public CheckBox Check(string key, Action changed)
    {
        var box = new CheckBox { Content = _fitted.Words(Texts[key]) };
        box.IsCheckedChanged += (_, _) => changed();
        Avalonia.Automation.AutomationProperties.SetName(box, Texts[key]);
        return box;
    }

    public ComboBox Choice(string nameKey, IEnumerable<string> itemKeys, Action changed)
    {
        var box = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = itemKeys.Select(key => Texts[key]).ToArray(),
            ItemTemplate = _fitted.Trimmed,
        };
        box.SelectionChanged += (_, _) => changed();
        Avalonia.Automation.AutomationProperties.SetName(box, Texts[nameKey]);
        return box;
    }

    public string Lower(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
