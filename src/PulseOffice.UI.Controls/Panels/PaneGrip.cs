using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Panels;

public sealed class PaneGrip : Border
{
    public const double Thickness = 6;

    private const double KeyStep = 16;

    private readonly Func<double> _width;
    private readonly Action<double> _resize;
    private readonly Action _settled;
    private double? _origin;
    private double _start;

    public PaneGrip(string name, Func<double> width, Action<double> resize, Action settled)
    {
        _width = width ?? throw new ArgumentNullException(nameof(width));
        _resize = resize ?? throw new ArgumentNullException(nameof(resize));
        _settled = settled ?? throw new ArgumentNullException(nameof(settled));
        Width = Thickness;
        Background = Brushes.Transparent;
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
        Focusable = true;
        FocusAdorner = null;
        Rename(name);
    }

    public void Rename(string name)
    {
        Avalonia.Automation.AutomationProperties.SetName(this, name);
        ToolTip.SetTip(this, name);
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        Light(true);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Light(_origin is not null || IsFocused);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        Light(true);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Light(false);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _origin = Position(e);
        _start = _width();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_origin is { } origin) _resize(_start + Position(e) - origin);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_origin is null) return;
        _origin = null;
        e.Pointer.Capture(null);
        _settled();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_origin is null) return;
        _origin = null;
        _settled();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Left or Key.Right)) return;
        _resize(_width() + (e.Key == Key.Left ? -KeyStep : KeyStep));
        _settled();
        e.Handled = true;
    }

    private double Position(PointerEventArgs e) => e.GetPosition(TopLevel.GetTopLevel(this)).X * (this.IsMirrored() ? -1 : 1);

    private void Light(bool on)
    {
        if (on) this.Themed(BackgroundProperty, Palette.Keys.BorderStrong);
        else Background = Brushes.Transparent;
    }
}
