using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Fields;

public sealed record LockedSize(double Width, double Height, bool Locked);

public sealed class SizeLock : UserControl
{
    static SizeLock() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<SizeLock>(null);

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new PulseOffice.UI.Controls.Accessibility.FieldAutomationPeer(this, namedByField: false);

    private readonly MeasureField _width;
    private readonly MeasureField _height;
    private readonly ToggleButton _lock;
    private double? _ratio;
    private bool _following;

    public SizeLock(MeasureEntry width, MeasureEntry height, LockedSize initial, ITextCatalog texts, IIconCatalog? icons = null)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(texts);
        _width = new MeasureField(width, initial.Width, texts, texts["size.width"], boxWidth: 80);
        _height = new MeasureField(height, initial.Height, texts, texts["size.height"], boxWidth: 80);
        _ratio = Ratio(initial.Width, initial.Height);
        _lock = new ToggleButton
        {
            IsChecked = initial.Locked,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = icons?.Find("size.lock") is { } geometry
                ? new IconView(geometry, m => m.IconSize).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary)
                : new TextBlock { Text = "∞" },
        }
            .Sized(ToggleButton.WidthProperty, m => m.ControlHeight)
            .Sized(ToggleButton.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0))
            .Sized(ToggleButton.HeightProperty, m => m.ControlHeight * 2 + m.SpacingMedium)
            .Sized(ToggleButton.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _lock.Classes.Add("iconChoice");
        AutomationProperties.SetName(_lock, texts["size.lock"]);
        ToolTip.SetTip(_lock, texts["size.lock"]);
        _lock.IsCheckedChanged += (_, _) => Remember();

        _width.ValueCommitted += (_, value) => Follow(ratio => _height.Value = value / ratio);
        _height.ValueCommitted += (_, value) => Follow(ratio => _width.Value = value * ratio);

        var labels = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnDefinitions =
            [
                new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = DialogRow.LabelColumnGroup },
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
            ],
        }.Sized(Grid.RowSpacingProperty, m => m.SpacingMedium);
        var widthLabel = new TextBlock { Text = texts["size.width"], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var heightLabel = new TextBlock { Text = texts["size.height"], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(_width, 1);
        Grid.SetRow(heightLabel, 1);
        Grid.SetRow(_height, 1);
        Grid.SetColumn(_height, 1);
        Grid.SetColumn(_lock, 2);
        Grid.SetRowSpan(_lock, 2);
        labels.Children.Add(widthLabel);
        labels.Children.Add(_width);
        labels.Children.Add(heightLabel);
        labels.Children.Add(_height);
        labels.Children.Add(_lock);
        _width.AttachScrubber(widthLabel);
        _height.AttachScrubber(heightLabel);
        ClipToBounds = false;
        Content = labels;
    }

    public MeasureField WidthField => _width;

    public MeasureField HeightField => _height;

    public ToggleButton LockButton => _lock;

    public LockedSize Value => new(_width.Read(), _height.Read(), _lock.IsChecked == true);

    private void Remember() => _ratio = Ratio(_width.Value, _height.Value);

    private double? Ratio(double width, double height) =>
        width > 0 && height > 0 && double.IsFinite(width / height) ? width / height : null;

    private void Follow(Action<double> change)
    {
        if (_following) return;
        if (_lock.IsChecked != true || _ratio is not { } ratio)
        {
            Remember();
            return;
        }
        _following = true;
        try
        {
            change(ratio);
        }
        finally
        {
            _following = false;
        }
    }
}

public sealed record SizeLockField(string Key, string Label, LockedSize Initial, string Unit, double Minimum, double Maximum, double Step, IIconCatalog? Icons = null)
    : CustomFormField(Key, Label)
{
    public override FormFieldEditor Create(ITextCatalog texts)
    {
        var units = new MeasureUnits(texts);
        MeasureEntry Entry() => new(new MeasureOptions(Unit, Minimum, Maximum, Step), units, CultureInfo.CurrentCulture);
        var control = new SizeLock(Entry(), Entry(), Initial, texts, Icons);
        return new FormFieldEditor(control, () => control.Value, Labelled: false)
        {
            Observe = changed =>
            {
                control.WidthField.ValueCommitted += (_, _) => changed();
                control.HeightField.ValueCommitted += (_, _) => changed();
            },
        };
    }
}
