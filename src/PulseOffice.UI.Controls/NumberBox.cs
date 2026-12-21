using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class NumberBox : UserControl
{
    private readonly NumberEntry _entry;
    private readonly TextBox _box;
    private double _value;

    public NumberBox(
        NumberEntry entry, double initial,
        string? unit = null, double boxWidth = 64)
    {
        _entry = entry ?? throw new ArgumentNullException(nameof(entry));
        _value = entry.Normalize(initial);

        _box = new TextBox
        {
            Width = boxWidth,
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            TextAlignment = TextAlignment.Right,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Sized(TextBox.PaddingProperty, m => new Thickness(m.SpacingSmall, 2));
        _box.Classes.Add("settingsNumber");
        _box.Classes.Add("measure");
        _box.LostFocus += (_, _) => Accept();
        _box.TextChanged += (_, _) =>
        {
            if (_box.IsFocused && _entry.TryParse(_box.Text, out var typed)) ValueTyped?.Invoke(this, typed);
        };
        _box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Accept();
                return;
            }
            if (e.Key == Key.Escape) Show();
            else if (e.Key == Key.Up) Step(1);
            else if (e.Key == Key.Down) Step(-1);
            else return;

            e.Handled = true;
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(_box);

        if (unit is { Length: > 0 })
            row.Children.Add(new TextBlock
            {
                Text = unit,
                VerticalAlignment = VerticalAlignment.Center,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        row.Children.Add(new StepButtons(Step));

        Content = new Border
        {
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = row,
            Classes = { "measureFrame" },
        }
            .Sized(Border.HeightProperty, m => m.ControlHeight)
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        Show();
    }

    public event EventHandler<double>? ValueCommitted;

    public event EventHandler<double>? ValueTyped;

    public double Value
    {
        get => _value;
        set
        {
            _value = _entry.Normalize(value);
            Show();
        }
    }

    public string Text => _box.Text ?? string.Empty;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == Avalonia.Automation.AutomationProperties.NameProperty)
            Avalonia.Automation.AutomationProperties.SetName(_box, change.GetNewValue<string?>());
        else if (change.Property == Avalonia.Automation.AutomationProperties.LabeledByProperty)
        {
            if (change.GetNewValue<Control?>() is { } label) Avalonia.Automation.AutomationProperties.SetLabeledBy(_box, label);
            else _box.ClearValue(Avalonia.Automation.AutomationProperties.LabeledByProperty);
        }
        else if (change.Property == Avalonia.Automation.AutomationProperties.HelpTextProperty)
            Avalonia.Automation.AutomationProperties.SetHelpText(_box, change.GetNewValue<string?>());
    }

    public double Read()
    {
        Accept();
        return _value;
    }

    private void Show() => _box.Text = _entry.Format(_value);

    private void Accept()
    {
        if (_box.Text == _entry.Format(_value)) return;
        if (!_entry.TryParse(_box.Text, out var typed))
        {
            Show();
            return;
        }

        Set(typed);
    }

    private void Step(int direction) => Set(_entry.Step(_value, direction));

    private void Set(double value)
    {
        var changed = Math.Abs(value - _value) > double.Epsilon;
        _value = value;
        Show();
        if (changed) ValueCommitted?.Invoke(this, value);
    }
}
