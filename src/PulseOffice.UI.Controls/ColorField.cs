using PulseOffice.Foundation.Colors;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class ColorFieldValue
{
    public string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var trimmed = text.Trim();
        if (!trimmed.StartsWith('#')) trimmed = "#" + trimmed;

        var digits = trimmed[1..];
        if (digits.Length == 3) digits = string.Concat(digits.Select(digit => new string(digit, 2)));
        if (digits.Length == 8) digits = digits[2..];

        return digits.Length == 6 && int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
            ? "#" + digits.ToUpperInvariant()
            : string.Empty;
    }

    public string Hex(uint? argb) => argb is { } value ? new ArgbColor(value).ToHashedHex() : string.Empty;

    public uint? Argb(string? text) =>
        ArgbColor.FromRgbHex(Normalize(text))?.Value;
}

public sealed record ColorField(string Key, string Label, string? Initial, bool AllowNone = true)
    : CustomFormField(Key, Label)
{
    public override FormFieldEditor Create(ITextCatalog texts)
    {
        var editor = new ColorFieldControl(new ColorFieldValue().Normalize(Initial), AllowNone, texts);
        Avalonia.Automation.AutomationProperties.SetName(editor, Label);
        return new FormFieldEditor(editor, () => editor.Value) { Observe = changed => editor.Changed += (_, _) => changed() };
    }
}

public sealed class ColorFieldControl : UserControl
{
    static ColorFieldControl() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<ColorFieldControl>(null);

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new PulseOffice.UI.Controls.Accessibility.FieldAutomationPeer(this, namedByField: true);

    private readonly ColorFieldValue _values = new();
    private readonly Border _swatch;
    private readonly TextBlock _caption;
    private readonly ITextCatalog _texts;
    private readonly string _emptyKey;
    private readonly ColorPickerView _picker;
    private readonly Button _face;

    public ColorFieldControl(string value, bool allowNone, ITextCatalog texts, IFlyoutDismissal? dismissal = null, string? emptyKey = null)
    {
        ArgumentNullException.ThrowIfNull(texts);

        _texts = texts;
        _emptyKey = emptyKey ?? (allowNone ? "colour.none" : "colour.automatic");
        Value = value;

        _swatch = new Border
        {
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(Border.HeightProperty, m => m.Scaled(16)).Sized(Border.WidthProperty, m => m.Scaled(22)).Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BorderBrushProperty, Palette.Keys.TextSecondary);

        _caption = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);

        var face = _face = new Button
        {
            Classes = { "fieldFace" },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { _swatch, _caption },
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
        }
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        _picker = new ColorPickerView(value.Length > 0 ? value : null, 1, texts, allowNone, clearKey: _emptyKey);
        _picker.Changed += (_, _) => Set(_picker.IsNone ? string.Empty : _picker.Value);

        var flyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            Content = _picker,
        };

        var flyouts = dismissal ?? new FlyoutDismissal();
        flyouts.PassThrough(flyout);
        face.Click += (_, _) => flyouts.Toggle(flyout, face);

        Content = face;
        Show();
    }

    public string Value { get; private set; }

    public event EventHandler? Changed;

    public void Select(string? value)
    {
        Value = _values.Normalize(value);
        _picker.Select(Value.Length > 0 ? Value : null);
        Show();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Set(string value)
    {
        Value = _values.Normalize(value);
        Show();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Show()
    {
        if (Value.Length > 0 && Color.TryParse(Value, out var colour))
        {
            _swatch.Background = new SolidColorBrush(colour);
            _caption.Text = Value;
        }
        else
        {
            _swatch.Background = Brushes.Transparent;
            _caption.Text = _texts[_emptyKey];
        }
        NameFace();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == Avalonia.Automation.AutomationProperties.NameProperty && _face is not null) NameFace();
    }

    private void NameFace()
    {
        var owner = Avalonia.Automation.AutomationProperties.GetName(this);
        Avalonia.Automation.AutomationProperties.SetName(_face, string.IsNullOrWhiteSpace(owner) ? _caption.Text : owner);
        Avalonia.Automation.AutomationProperties.SetHelpText(_face, _caption.Text);
    }
}
