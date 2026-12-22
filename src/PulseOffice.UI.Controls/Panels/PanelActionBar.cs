using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Panels;

public sealed record PanelAction(string Key, string Icon, string Tip)
{
    public bool StartsGroup { get; init; }

    public bool Trailing { get; init; }
}

public sealed class PanelActionBar : UserControl
{
    private readonly Dictionary<string, Button> _buttons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PanelAction> _actions = new(StringComparer.Ordinal);
    private readonly List<Panel> _sides = [];

    public PanelActionBar(IIconCatalog icons, IEnumerable<PanelAction> actions)
    {
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(actions);

        var leading = new WrapPanel { ItemSpacing = 1, LineSpacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var trailing = new WrapPanel { ItemSpacing = 2, LineSpacing = 2 };
        foreach (var action in actions)
        {
            Panel target = action.Trailing ? trailing : leading;
            if (action.StartsGroup && target.Children.Count > 0) target.Children.Add(Separator());
            var button = Button(icons, action);
            _buttons[action.Key] = button;
            _actions[action.Key] = action;
            target.Children.Add(button);
        }

        _sides.Add(leading);
        _sides.Add(trailing);
        UpdateSeparators();

        trailing.VerticalAlignment = VerticalAlignment.Top;
        var row = new ActionRow(leading, trailing, [.. _buttons.Values]);

        Content = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = row,
        }.Sized(Border.PaddingProperty, m => new Thickness(0, m.SpacingSmall, 0, 0)).Themed(Border.BorderBrushProperty, Palette.Keys.Border);
    }

    public event EventHandler<string>? Invoked;

    public IReadOnlyList<string> Keys => [.. _buttons.Keys];

    public int SeparatorsShown => _sides.Sum(side => side.Children.OfType<Border>().Count(separator => separator.IsVisible));

    public string Tip(string key) => _actions[key].Tip;

    public bool IsActionEnabled(string key) => _buttons.TryGetValue(key, out var button) && button.IsEnabled && button.IsVisible;

    public bool IsActionVisible(string key) => _buttons.TryGetValue(key, out var button) && button.IsVisible;

    public void SetEnabled(string key, bool enabled)
    {
        if (_buttons.TryGetValue(key, out var button)) button.IsEnabled = enabled;
    }

    public void SetVisible(string key, bool visible)
    {
        if (!_buttons.TryGetValue(key, out var button) || button.IsVisible == visible) return;
        button.IsVisible = visible;
        UpdateSeparators();
    }

    private void UpdateSeparators()
    {
        foreach (var side in _sides)
        {
            var children = side.Children;
            for (var index = 0; index < children.Count; index++)
            {
                if (children[index] is not Border separator) continue;
                var before = children.Take(index).Any(child => child is Button && child.IsVisible);
                var after = children.Skip(index + 1).TakeWhile(child => child is Button).Any(child => child.IsVisible);
                separator.IsVisible = before && after;
            }
        }
    }

    public bool Press(string key)
    {
        if (!IsActionEnabled(key)) return false;
        Invoked?.Invoke(this, key);
        return true;
    }

    private Button Button(IIconCatalog icons, PanelAction action)
    {
        var button = new Button
        {
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = icons.Find(action.Icon) is { } geometry
                ? new IconView(geometry, m => m.IconSize) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                : new TextBlock { Text = action.Tip },
        }
            .Sized(Avalonia.Controls.Button.WidthProperty, m => m.TargetHeight > 0 ? m.ControlHeight : m.ControlHeight + 2)
            .Sized(Avalonia.Controls.Button.HeightProperty, m => m.ControlHeight);
        button.Classes.Add("ribbon");
        button.Classes.Add("panelAction");
        ToolTip.SetTip(button, action.Tip);
        ToolTip.SetShowOnDisabled(button, true);
        AutomationProperties.SetName(button, action.Tip);
        button.Click += (_, args) =>
        {
            args.Handled = true;
            Invoked?.Invoke(this, action.Key);
        };
        return button;
    }

    private Border Separator() => new Border
    {
        Width = 1,
        Margin = new Thickness(3, 0),
        VerticalAlignment = VerticalAlignment.Center,
    }.Sized(Border.HeightProperty, m => m.Scaled(16)).Themed(Border.BackgroundProperty, Palette.Keys.Border);
}

internal sealed class ActionRow : Panel
{
    private const double Gap = 2;
    private const double TightestButton = 0.75;
    private readonly Control _leading;
    private readonly Control _trailing;
    private readonly IReadOnlyList<Button> _buttons;
    private bool _stacked;

    public ActionRow(Control leading, Control trailing, IReadOnlyList<Button> buttons)
    {
        _leading = leading;
        _trailing = trailing;
        _buttons = buttons;
        Children.Add(leading);
        Children.Add(trailing);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var together = Natural();
        if (together > availableSize.Width) together = Tightened(together, availableSize.Width);
        _stacked = together > availableSize.Width;
        if (!_stacked) return new Size(together, Math.Max(_leading.DesiredSize.Height, _trailing.DesiredSize.Height));
        _leading.Measure(availableSize);
        _trailing.Measure(availableSize);
        return new Size(Math.Max(_leading.DesiredSize.Width, _trailing.DesiredSize.Width), _leading.DesiredSize.Height + Gap + _trailing.DesiredSize.Height);
    }

    private double Natural()
    {
        foreach (var button in _buttons) button.MaxWidth = double.PositiveInfinity;
        _trailing.Measure(Size.Infinity);
        _leading.Measure(Size.Infinity);
        return _leading.DesiredSize.Width + _trailing.DesiredSize.Width + Gap;
    }

    private double Tightened(double natural, double available)
    {
        var shown = _buttons.Where(button => button.IsVisible).ToList();
        var buttons = shown.Sum(button => button.DesiredSize.Width);
        if (buttons <= 0) return natural;
        var scale = Math.Max(TightestButton, (available - (natural - buttons)) / buttons);
        foreach (var button in shown) button.MaxWidth = Math.Floor(button.DesiredSize.Width * scale);
        _trailing.Measure(Size.Infinity);
        _leading.Measure(Size.Infinity);
        return _leading.DesiredSize.Width + _trailing.DesiredSize.Width + Gap;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var trailing = Math.Min(_trailing.DesiredSize.Width, finalSize.Width);
        if (_stacked)
        {
            _leading.Arrange(new Rect(0, 0, finalSize.Width, _leading.DesiredSize.Height));
            _trailing.Arrange(new Rect(finalSize.Width - trailing, _leading.DesiredSize.Height + Gap, trailing, _trailing.DesiredSize.Height));
        }
        else
        {
            _leading.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - trailing - Gap), finalSize.Height));
            _trailing.Arrange(new Rect(finalSize.Width - trailing, 0, trailing, _trailing.DesiredSize.Height));
        }
        return finalSize;
    }
}
