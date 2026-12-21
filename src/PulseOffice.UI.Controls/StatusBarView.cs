using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class StatusBarView : ContentControl
{
    private readonly IStatusBarService _status;
    private readonly StackPanel _module;
    private readonly DockPanel _left;
    private readonly StackPanel _right;
    private readonly StackPanel _activities = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly Dictionary<string, TextBox> _inputs = new(StringComparer.Ordinal);
    private readonly ContentControl _historySlot = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ContentControl _zoomSlot = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };

    public event EventHandler<string>? CommandRequested;

    public StatusBarView(IStatusBarService status)
    {
        _status = status ?? throw new ArgumentNullException(nameof(status));

        _module = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        _left = new DockPanel { LastChildFill = false, ClipToBounds = true };
        _right = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        this.Sized(StatusBarView.HeightProperty, m => m.StatusBarHeight);
        BorderThickness = new Thickness(0, 1, 0, 0);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto,Auto") };
        Grid.SetColumn(_zoomSlot, 3);
        grid.Children.Add(_zoomSlot);
        Grid.SetColumn(_historySlot, 4);
        grid.Children.Add(_historySlot);
        Grid.SetColumn(_module, 0);
        Grid.SetColumn(_left, 1);
        Grid.SetColumn(_right, 2);
        grid.Children.Add(_module);
        grid.Children.Add(_left);
        grid.Children.Add(_right);

        Content = new Border
        {
            Child = grid,
            BorderThickness = new Thickness(0, 1, 0, 0),
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, 0))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        _status.Changed += OnStatusChanged;
        AttachedToVisualTree += (_, _) =>
        {
            _status.Changed -= OnStatusChanged;
            _status.Changed += OnStatusChanged;
            Refresh();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _status.Changed -= OnStatusChanged;
            _pendingRefresh?.Abort();
            _pendingRefresh = null;
        };

        Refresh();
    }

    private Avalonia.Threading.DispatcherOperation? _pendingRefresh;

    private void OnStatusChanged(object? sender, EventArgs e)
    {
        if (_pendingRefresh is { Status: Avalonia.Threading.DispatcherOperationStatus.Pending }) return;
        _pendingRefresh = Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(Refresh);
    }

    private static ContextMenu OptionsMenu(StatusSegment segment)
    {
        var menu = new ContextMenu();
        foreach (var option in segment.Options)
        {
            var item = new MenuItem { Header = option.Label, ToggleType = MenuItemToggleType.CheckBox };
            item.Click += (_, _) => option.Toggle();
            menu.Items.Add(item);
        }

        menu.Opening += (_, _) =>
        {
            foreach (var (item, option) in menu.Items.OfType<MenuItem>().Zip(segment.Options)) item.IsChecked = option.IsChecked();
        };
        return menu;
    }

    public void UseHistory(Control button) => _historySlot.Content = button;

    public void UseZoom(Control button) => _zoomSlot.Content = button;

    public void ShowModule(string? brandName, string? accentHex)
    {
        _module.Children.Clear();
        _module.IsVisible = brandName is { Length: > 0 };

        if (!_module.IsVisible || accentHex is null) return;

        var accent = new SolidColorBrush(Color.Parse(accentHex));

        _module.Children.Add(new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = accent,
            VerticalAlignment = VerticalAlignment.Center,
        });

        _module.Children.Add(new TextBlock
        {
            Text = brandName,
            FontWeight = FontWeight.SemiBold,
            Foreground = accent,
            VerticalAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0)));
    }

    public bool IsFrozen
    {
        get => _frozen;
        set
        {
            if (_frozen == value) return;
            _frozen = value;
            Refresh();
        }
    }

    private bool _frozen;

    public void Refresh()
    {
        if (!_frozen) RefreshSegments();
        RefreshActivities();
    }

    private void RefreshSegments()
    {
        _left.Children.Clear();
        _right.Children.Clear();

        var window = TopLevel.GetTopLevel(this);
        foreach (var segment in _status.Segments.Where(segment => _status.IsShownIn(window, segment)))
        {
            if (segment.Accept is not null)
            {
                var input = InputFor(segment);
                DockPanel.SetDock(input, Dock.Left);
                if (segment.Kind == StatusSegmentKind.Permanent) _right.Children.Add(input);
                else _left.Children.Add(input);
                continue;
            }

            var block = new TextBlock
            {
                Text = Shown(segment).Text,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0))
                .Themed(
                TextBlock.ForegroundProperty,

                segment.Kind == StatusSegmentKind.Transient
                    ? Palette.Keys.TextPrimary
                    : Palette.Keys.TextSecondary);

            ToolTip.SetTip(block, Shown(segment).Tooltip ?? Shown(segment).Text);
            if (segment.Kind == StatusSegmentKind.Transient)
            {
                Avalonia.Automation.AutomationProperties.SetName(block, Shown(segment).Text);
                Avalonia.Automation.AutomationProperties.SetLiveSetting(block, Avalonia.Automation.AutomationLiveSetting.Polite);
            }
            Control shown = block;
            if (segment.CommandId is { Length: > 0 } commandId)
            {
                block.Margin = default;
                var link = new Button
                {
                    Content = block,
                    Padding = new Thickness(6, 0),
                    MinHeight = 0,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Center,
                }.Sized(Button.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
                link.Classes.Add("ribbon");
                ToolTip.SetTip(link, Shown(segment).Tooltip ?? Shown(segment).Text);
                Avalonia.Automation.AutomationProperties.SetName(link, Shown(segment).Text);
                link.Click += (_, _) => CommandRequested?.Invoke(this, commandId);
                shown = link;
            }
            if (segment.Options.Count > 0) shown.ContextMenu = OptionsMenu(segment);
            DockPanel.SetDock(shown, Dock.Left);

            if (segment.Kind == StatusSegmentKind.Permanent) _right.Children.Add(shown);
            else _left.Children.Add(shown);
        }

        DockPanel.SetDock(_activities, Dock.Left);
        _left.Children.Add(_activities);
    }

    private void RefreshActivities()
    {
        _activities.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
        _activities.Children.Clear();
        foreach (var activity in _status.Activities)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
            panel.Children.Add(new TextBlock
            {
                Text = activity.Description,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSize - 1));

            panel.Children.Add(new ProgressBar
            {
                Height = 4,
                Minimum = 0,
                Maximum = 1,
                Value = System.Math.Max(activity.Progress, 0),

                IsIndeterminate = activity.Progress < 0,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(ProgressBar.WidthProperty, m => m.Scaled(90)));

            if (activity is { CanCancel: true, CancelText: { Length: > 0 } cancelText })
            {
                var cancel = new Button
                {
                    Content = cancelText,
                    MinHeight = 0,
                    VerticalAlignment = VerticalAlignment.Center,
                }
                    .Sized(Button.FontSizeProperty, m => m.FontSize - 1)
                    .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 0));
                cancel.Click += (_, _) => activity.Cancel();
                panel.Children.Add(cancel);
            }

            _activities.Children.Add(panel);
        }
    }

    private WeakReference<Avalonia.Input.IInputElement>? _returnFocus;

    private void RememberFocus(TextBox input)
    {
        if (input.IsFocused) return;
        _returnFocus = TopLevel.GetTopLevel(input)?.FocusManager?.GetFocusedElement() is { } focused ? new WeakReference<Avalonia.Input.IInputElement>(focused) : null;
    }

    private void ReturnFocus(TextBox input)
    {
        Avalonia.Input.IInputElement? target = null;
        _returnFocus?.TryGetTarget(out target);
        _returnFocus = null;
        if (target is Visual returning && TopLevel.GetTopLevel(returning) is not null && !ReferenceEquals(target, input) && target.IsEffectivelyVisible) target.Focus();
    }

    public TextBox? InputOf(string id) => _inputs.TryGetValue(id, out var input) ? input : null;

    private StatusSegmentState Shown(StatusSegment segment) => _status.StateIn(TopLevel.GetTopLevel(this), segment);

    private TextBox InputFor(StatusSegment segment)
    {
        if (!_inputs.TryGetValue(segment.Id, out var input))
        {
            input = new TextBox
            {
                MinHeight = 0,
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
            }.Sized(TextBox.MinWidthProperty, m => m.Scaled(110))
                .Sized(TextBox.HeightProperty, m => m.StatusBarHeight - 2)
                .Sized(TextBox.PaddingProperty, m => new Thickness(m.SpacingSmall, 0))
                .Sized(TextBox.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBox.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0));
            input.Themed(TextBox.ForegroundProperty, Palette.Keys.TextSecondary);
            input.GotFocus += (_, _) =>
            {
                input.BorderThickness = new Thickness(1);
                input.SelectAll();
            };
            input.LostFocus += (_, _) =>
            {
                input.BorderThickness = new Thickness(0);
                input.Text = Shown(segment).Text;
            };
            input.KeyDown += (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Escape)
                {
                    input.Text = Shown(segment).Text;
                    ReturnFocus(input);
                    e.Handled = true;
                }
                else if (e.Key == Avalonia.Input.Key.Enter)
                {
                    if (segment.Accept?.Invoke(input.Text ?? string.Empty) == true)
                    {
                        input.Text = Shown(segment).Text;
                        ReturnFocus(input);
                    }
                    else input.SelectAll();
                    e.Handled = true;
                }
            };
            input.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, (_, _) => RememberFocus(input), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            segment.FocusRequested += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(
                () =>
                {
                    RememberFocus(input);
                    input.Focus(Avalonia.Input.NavigationMethod.Tab);
                }, Avalonia.Threading.DispatcherPriority.Background);
            _inputs[segment.Id] = input;
        }
        if (!input.IsFocused) input.Text = Shown(segment).Text;
        Avalonia.Automation.AutomationProperties.SetName(input, Shown(segment).AccessibleName ?? Shown(segment).Text);
        ToolTip.SetTip(input, Shown(segment).Tooltip ?? Shown(segment).Text);
        (input.Parent as Panel)?.Children.Remove(input);
        return input;
    }
}
