using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PulseOffice.Shell.Surfaces;

public sealed class CommandMenuBar : Menu, PulseOffice.UI.Controls.Text.ITextEditingCompanion
{
    private TopLevel? _top;
    private bool _chord;

    protected override Type StyleKeyOverride => typeof(Menu);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        _top?.AddHandler(KeyDownEvent, OnTopKeyDown, RoutingStrategies.Tunnel, true);
        _top?.AddHandler(KeyUpEvent, OnTopKeyUp, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _top?.RemoveHandler(KeyDownEvent, OnTopKeyDown);
        _top?.RemoveHandler(KeyUpEvent, OnTopKeyUp);
        _top = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsKeyboardFocusWithinProperty && !IsKeyboardFocusWithin && !IsOpen) SelectedIndex = -1;
    }

    private void OnTopKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftAlt or Key.RightAlt) _chord = false;
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Alt)) _chord = true;
    }

    public override void Open()
    {
        if (_chord) return;
        base.Open();
    }

    private void OnTopKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.LeftAlt or Key.RightAlt)) return;
        if (_chord && e.Route == RoutingStrategies.Tunnel) e.Handled = true;
        if (_chord) Avalonia.Threading.Dispatcher.UIThread.Post(() => _chord = false, Avalonia.Threading.DispatcherPriority.Input);
        if (IsOpen && !Items.OfType<MenuItem>().Any(item => item.IsSubMenuOpen)) Close();
    }
}
