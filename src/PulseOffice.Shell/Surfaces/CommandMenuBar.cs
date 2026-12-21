using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PulseOffice.Shell.Surfaces;

public sealed class CommandMenuBar : Menu, PulseOffice.UI.Controls.Text.ITextEditingCompanion
{
    private TopLevel? _top;

    protected override Type StyleKeyOverride => typeof(Menu);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        _top?.AddHandler(KeyUpEvent, OnTopKeyUp, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _top?.RemoveHandler(KeyUpEvent, OnTopKeyUp);
        _top = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnTopKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.LeftAlt or Key.RightAlt) || !IsOpen) return;
        if (!Items.OfType<MenuItem>().Any(item => item.IsSubMenuOpen)) Close();
    }
}
