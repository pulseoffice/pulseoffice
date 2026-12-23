using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Conditional;

public sealed class ConditionalValuePrompt : UserControl, ILivePreviewContent, IDialogFooterOwner
{
    private readonly ConditionalGalleryEntry _entry;
    private readonly IConditionalRuleCatalog _catalog;
    private readonly IConditionalRuleCompletion _completion;
    private readonly string _language;
    private readonly List<TextBox> _values = [];
    private readonly ComboBox? _period;
    private readonly ComboBox _style;
    private readonly TextBlock _message = new();
    private readonly DialogFooter _footer;
    private ConditionalRule _rule;

    public ConditionalValuePrompt(ConditionalGalleryEntry entry, ConditionalRule initial, IConditionalRuleCatalog catalog, ITextCatalog texts, IConditionalRuleCompletion completion)
    {
        _entry = entry ?? throw new ArgumentNullException(nameof(entry));
        _rule = initial ?? throw new ArgumentNullException(nameof(initial));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        ArgumentNullException.ThrowIfNull(texts);
        _completion = completion ?? throw new ArgumentNullException(nameof(completion));
        _language = texts.Language.ToCode();
        var row = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        if (entry.Need == ConditionalValueNeed.Period)
        {
            var periods = Enum.GetValues<DatePeriod>();
            _period = new ComboBox
            {
                ItemsSource = periods.Select(period => texts["condition.period." + Camel(period.ToString())]).ToList(),
                SelectedIndex = Array.IndexOf(periods, initial.DatePeriod),
            }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(180));
            AutomationProperties.SetName(_period, texts["condition.period"]);
            _period.SelectionChanged += (_, _) => Changed();
            row.Children.Add(_period);
        }
        else
        {
            var count = entry.Need == ConditionalValueNeed.TwoNumbers ? 2 : 1;
            for (var index = 0; index < count; index++)
            {
                if (index > 0) row.Children.Add(new TextBlock { Text = texts["conditional.and"], VerticalAlignment = VerticalAlignment.Center });
                var box = new TextBox { Text = Display(index < initial.Operands.Count ? initial.Operands[index] : string.Empty), Width = count == 1 ? 180 : 96 };
                AutomationProperties.SetName(box, texts[index == 0 ? "condition.first" : "condition.second"]);
                box.TextChanged += (_, _) => Changed();
                box.KeyDown += (_, e) =>
                {
                    if (e.Key != Key.Enter) return;
                    e.Handled = true;
                    Confirm();
                };
                _values.Add(box);
                row.Children.Add(box);
            }
        }

        _style = new ComboBox
        {
            ItemsSource = catalog.StylePresets.Select(preset => texts[$"conditional.style.{preset.Key}"]).ToList(),
            SelectedIndex = Math.Max(0, catalog.StylePresets.ToList().IndexOf(catalog.PresetOf(initial.Style) ?? catalog.StylePresets[0])),
        }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(220));
        AutomationProperties.SetName(_style, texts["conditional.style"]);
        _style.SelectionChanged += (_, _) => Changed();

        _message.Text = texts["conditional.error.value"];
        _message.IsVisible = false;
        _message.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _message.Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);

        _footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["prompt.confirm"], Confirm, primary: true);

        Content = new StackPanel
        {
            Children =
            {
                row,
                new TextBlock { Text = texts["conditional.prompt.with"] }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                _style,
                _message,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
    }

    public event EventHandler<object?>? Completed;

    public event EventHandler? PreviewChanged;

    public Control? Footer => _footer;

    public IReadOnlyList<TextBox> Values => _values;

    public ComboBox StyleBox => _style;

    public object? PreviewResult() => Current();

    public ConditionalRule? Current()
    {
        var style = _catalog.StyleOf(_catalog.StylePresets[Math.Max(0, _style.SelectedIndex)]);
        var rule = _rule with { Style = style };
        if (_period is not null) return rule with { DatePeriod = Enum.GetValues<DatePeriod>()[Math.Max(0, _period.SelectedIndex)] };
        var operands = _values.Select(box => Operand(box.Text ?? string.Empty)).ToList();
        if (operands.Any(operand => operand.Length == 0)) return null;
        if (_entry.Need == ConditionalValueNeed.Count && !(double.TryParse(operands[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var count) && count >= 1
            && count <= (rule.Operator is ConditionOperator.TopPercent or ConditionOperator.BottomPercent ? 100 : 1000)))
            return null;
        return _entry.Need is ConditionalValueNeed.Number or ConditionalValueNeed.TwoNumbers
            ? _completion.Compared(rule, operands, _language)
            : rule with { Operands = operands };
    }

    private void Changed()
    {
        _message.IsVisible = false;
        PreviewChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Confirm()
    {
        if (Current() is { } rule)
        {
            Completed?.Invoke(this, rule);
            return;
        }
        _message.IsVisible = true;
    }

    private string Operand(string typed)
    {
        if (_entry.Need == ConditionalValueNeed.Text) return typed;
        var operand = _completion.Operand(typed);
        return _entry.Need == ConditionalValueNeed.Count && double.TryParse(operand, NumberStyles.Float, CultureInfo.InvariantCulture, out var count)
            ? Math.Round(count).ToString(CultureInfo.InvariantCulture)
            : operand;
    }

    private string Display(string operand) => _entry.Need == ConditionalValueNeed.Text ? operand : _completion.Shown(operand);

    private string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
