using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Rows;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Forms;

public sealed record InfoField(string Key, string Label, string Value) : CustomFormField(Key, Label)
{
    public override FormFieldEditor Create(ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        var text = new SelectableTextBlock
        {
            Text = Value,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = metrics.FontSize,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        return new FormFieldEditor(text, () => Value);
    }
}

public sealed record CustomPropertyItem(string Name, string Value, int Kind);

public sealed record CustomPropertiesField(string Key, string Label, IReadOnlyList<CustomPropertyItem> Initial, IReadOnlyList<string> Kinds)
    : CustomFormField(Key, Label)
{
    public int? YesNoKind { get; init; }

    public Func<CustomPropertyItem, string?> Problem { get; init; } = _ => null;

    public override FormFieldEditor Create(ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        var editor = new CustomPropertiesEditor(texts, metrics, Initial, Kinds, YesNoKind);
        return new FormFieldEditor(editor, () => editor.Rows.Where(item => item.Name.Trim().Length > 0).ToList(), Labelled: false)
        {
            ValidateAsync = () => Task.FromResult(editor.Validate(Problem)),
        };
    }
}

public sealed class CustomPropertiesEditor : ConditionRowsEditor<CustomPropertyItem>
{
    private readonly IReadOnlyList<string> _kinds;
    private readonly int? _yesNoKind;

    public CustomPropertiesEditor(ITextCatalog texts, DesignTokens.Metrics metrics, IReadOnlyList<CustomPropertyItem> initial, IReadOnlyList<string> kinds, int? yesNoKind = null)
        : base(texts, metrics, new ConditionRowsLayout(
            ["properties.custom.name", "properties.custom.value", "properties.custom.kind"], "*,*,Auto", "properties.custom.add", "properties.custom.empty"))
    {
        _kinds = kinds;
        _yesNoKind = yesNoKind;
        Load(initial);
    }

    protected override CustomPropertyItem NewRow() => new(string.Empty, string.Empty, 0);

    public bool Validate(Func<CustomPropertyItem, string?> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        Editor? first = null;
        foreach (var editor in Editors.Cast<Editor>())
        {
            var item = editor.Read();
            var found = item.Name.Length > 0 ? problem(item) : null;
            editor.Show(found);
            if (found is not null) first ??= editor;
        }

        first?.FocusValue();
        return first is null;
    }

    protected override IConditionRowEditor<CustomPropertyItem> CreateEditor(CustomPropertyItem row) => new Editor(row, Texts, Metrics, _kinds, _yesNoKind);

    private sealed class Editor : IConditionRowEditor<CustomPropertyItem>
    {
        private readonly TextBox _name;
        private readonly TextBox _value;
        private readonly ComboBox _kind;
        private readonly ComboBox _yesNo;
        private readonly TextBlock _problem;
        private readonly StackPanel _valueCell;
        private readonly int? _yesNoKind;

        public Editor(CustomPropertyItem row, ITextCatalog texts, DesignTokens.Metrics metrics, IReadOnlyList<string> kinds, int? yesNoKind)
        {
            _name = new TextBox { Text = row.Name, PlaceholderText = texts["properties.custom.name"] };
            _value = new TextBox { Text = row.Value, PlaceholderText = texts["properties.custom.value"] };
            _kind = new ComboBox { ItemsSource = kinds, SelectedIndex = Math.Clamp(row.Kind, 0, kinds.Count - 1), MinWidth = 96 };
            Avalonia.Automation.AutomationProperties.SetName(_kind, texts["properties.custom.kind"]);
            Avalonia.Automation.AutomationProperties.SetName(_name, texts["properties.custom.name"]);
            Avalonia.Automation.AutomationProperties.SetName(_value, texts["properties.custom.value"]);

            _yesNoKind = yesNoKind;
            _yesNo = new ComboBox
            {
                ItemsSource = new[] { texts["properties.custom.yes"], texts["properties.custom.no"] },
                SelectedIndex = IsYes(row.Value) ? 0 : 1,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            Avalonia.Automation.AutomationProperties.SetName(_yesNo, texts["properties.custom.value"]);
            _problem = new TextBlock { FontSize = metrics.FontSizeSmall, TextWrapping = TextWrapping.Wrap, IsVisible = false }
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);
            _valueCell = new StackPanel { Spacing = 2, Children = { _value, _yesNo, _problem } };

            _value.TextChanged += (_, _) => Show(null);
            _kind.SelectionChanged += (_, _) => FollowKind();
            FollowKind();
        }

        private bool AsksYesNo => _kind.SelectedIndex == _yesNoKind;

        private static bool IsYes(string value) => value.Trim() is "1" || bool.TryParse(value, out var yes) && yes;

        private void FollowKind()
        {
            _value.IsVisible = !AsksYesNo;
            _yesNo.IsVisible = AsksYesNo;
            Show(null);
        }

        public void Show(string? problem)
        {
            _problem.Text = problem ?? string.Empty;
            _problem.IsVisible = problem is not null;
            _value.Classes.Set("invalid", problem is not null);
        }

        public void FocusValue() => _value.Focus();

        public IReadOnlyList<Control> Cells => [_name, _valueCell, _kind];

        public Control First => _name;

        public CustomPropertyItem Read() => new(_name.Text?.Trim() ?? string.Empty, AsksYesNo ? _yesNo.SelectedIndex == 0 ? "true" : "false" : _value.Text ?? string.Empty, Math.Max(0, _kind.SelectedIndex));

        public void Arrange(int position)
        {
        }
    }
}
