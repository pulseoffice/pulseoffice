using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Settings;
using PulseOffice.Settings.Navigation;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Settings;

public sealed class SettingRow
{
    private const double FieldWidth = 220;

    private readonly SettingsViewServices _services;
    private readonly SettingField _field;
    private readonly Border _dot;
    private readonly Button _reset;
    private readonly TextBlock _hint;
    private readonly StackPanel _pills;
    private bool _hovered;

    public SettingRow(SettingDefinition definition, SettingsViewServices services)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _services = services ?? throw new ArgumentNullException(nameof(services));

        _field = services.Editors.Create(new SettingEditorContext(
            definition, services.Settings, services.Texts, services.Icons, Apply));

        _dot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(Border.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
        _dot.Bind(Border.BackgroundProperty, _dot.GetResourceObservable("PulseAccent"));
        ToolTip.SetTip(_dot, services.Texts["settings.modified"]);

        _reset = ResetButton();
        ShowReset();
        _hint = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextDisabled);
        _pills = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        View = Layout();
        Update();
    }

    public SettingDefinition Definition { get; }

    public Control View { get; }

    public Avalonia.Input.InputElement? Field =>
        new[] { _field.View }.Concat(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(_field.View))
            .OfType<Avalonia.Input.InputElement>()
            .FirstOrDefault(element => element.Focusable && element.IsEffectivelyEnabled);

    public void Refresh()
    {
        _field.Refresh();
        Update();
    }

    private void Apply(object value)
    {
        try
        {
            _services.Settings.Set(Definition.Key, value);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Refresh();
        }
    }

    private void Update()
    {
        var state = _services.States.Of(Definition);

        _dot.Opacity = state.IsModified ? 1 : 0;
        _reset.IsVisible = state.CanReset;
        ShowReset();
        _field.View.IsEnabled = !state.IsLocked;

        _hint.Text = _field.Hint;
        _hint.IsVisible = !string.IsNullOrEmpty(_field.Hint);

        _pills.Children.Clear();
        if (state.RequiresRestart) _pills.Children.Add(Pill(_services.Texts["settings.restart"], Palette.Keys.Info));
        if (state.IsLocked) _pills.Children.Add(Pill(_services.Texts["settings.locked"], Palette.Keys.Warning));
        _pills.IsVisible = _pills.Children.Count > 0;
    }

    private Control Layout()
    {
        var texts = _services.Texts;
        AutomationProperties.SetName(_field.View, texts[Definition.TitleKey]);
        if (texts.Contains(Definition.DescriptionKey)) AutomationProperties.SetHelpText(_field.View, texts[Definition.DescriptionKey]);
        var title = new TextBlock
        {
            Text = texts[Definition.TitleKey],
            FontWeight = FontWeight.Medium,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

        var heading = new DockPanel();
        DockPanel.SetDock(_dot, Dock.Left);
        heading.Children.Add(_dot);
        heading.Children.Add(title);

        var labels = new StackPanel
        {
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        labels.Children.Add(heading);

        if (texts.Contains(Definition.DescriptionKey))
            labels.Children.Add(new Dialogs.HelpTip(texts[Definition.DescriptionKey], texts)
                .Sized(Dialogs.HelpTip.MarginProperty, m => new Thickness(_dot.Width + m.SpacingSmall, 0, 0, 0)));

        _hint.Sized(TextBlock.MarginProperty, m => new Thickness(_dot.Width + m.SpacingSmall, 0, 0, 0));
        _pills.Sized(StackPanel.MarginProperty, m => new Thickness(_dot.Width + m.SpacingSmall, 2, 0, 0));
        labels.Children.Add(_hint);
        labels.Children.Add(_pills);

        var control = new Panel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _field.View },
        }.Sized(Panel.MinWidthProperty, m => _field.IsWide ? 0 : m.Scaled(FieldWidth));
        _field.View.HorizontalAlignment = _field.IsWide ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
        }
            .Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium)
            .Sized(Grid.RowSpacingProperty, m => _field.IsWide ? m.SpacingMedium : 0);
        Grid.SetColumn(_reset, 1);
        if (_field.IsWide)
        {
            Grid.SetRow(control, 1);
            Grid.SetColumnSpan(control, 3);
        }
        else
        {
            Grid.SetColumn(control, 2);
        }
        grid.Children.Add(labels);
        grid.Children.Add(_reset);
        grid.Children.Add(control);

        var row = new Border
        {
            Background = Brushes.Transparent,
            Child = grid,
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge - 2, m.SpacingMedium + 2));

        row.PointerEntered += (_, _) => Hover(true);
        row.PointerExited += (_, _) => Hover(false);
        return row;
    }

    private void Hover(bool hovered)
    {
        _hovered = hovered;
        ShowReset();
    }

    private void ShowReset() =>
        _reset.Opacity = _hovered || _reset.IsKeyboardFocusWithin || !InterfaceMetrics.GetCurrent(_reset).RevealsActionsOnHover ? 1 : 0;

    public double ResetOpacity => _reset.Opacity;

    private Button ResetButton()
    {
        var button = new Button
        {
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = _services.Icons.Find("ui.reset") is { } geometry
                ? new IconView(geometry, m => m.IconSize - 2).Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary)
                : "↺",
        }
            .Sized(Button.WidthProperty, m => m.ControlHeight)
            .Sized(Button.HeightProperty, m => m.ControlHeight);

        button.Classes.Add("ribbon");
        ToolTip.SetTip(button, _services.Texts["settings.reset"]);
        AutomationProperties.SetName(button, _services.Texts["settings.reset"]);
        button.PropertyChanged += (_, change) =>
        {
            if (change.Property == InterfaceMetrics.CurrentProperty) ShowReset();
        };
        button.GotFocus += (_, _) => ShowReset();
        button.LostFocus += (_, _) => ShowReset();
        button.Click += (_, _) => _services.States.Reset(Definition);
        return button;
    }

    private Border Pill(string text, string colourKey)
    {
        var label = new TextBlock
        {
            Text = text,
            FontWeight = FontWeight.Medium,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall - 0.5).Themed(TextBlock.ForegroundProperty, colourKey);

        return new Border
        {
            CornerRadius = new CornerRadius(999),
            BorderThickness = new Thickness(1),
            Child = label,
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall + 2, 1)).Themed(Border.BorderBrushProperty, colourKey)
         .Themed(Border.BackgroundProperty, Palette.Keys.Hover);
    }
}
