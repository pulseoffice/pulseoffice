using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Shortcuts;

public sealed class KeyCaptureBox : Border, IKeyCaptureTarget
{
    private readonly IShortcutCapture _capture;
    private readonly IGestureNotation _notation;
    private readonly TextBlock _text;
    private readonly string _idlePrompt;
    private readonly string _activePrompt;
    private readonly string? _caption;
    private string? _shown;

    public KeyCaptureBox(IShortcutCapture capture, IGestureNotation notation, string idlePrompt, string activePrompt, string? caption = null)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _notation = notation ?? throw new ArgumentNullException(nameof(notation));
        _idlePrompt = idlePrompt;
        _activePrompt = activePrompt;
        _caption = caption;

        Focusable = true;
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(this, Avalonia.Automation.Peers.AutomationControlType.Edit);
        Cursor = new Cursor(StandardCursorType.Hand);
        this.Sized(KeyCaptureBox.MinHeightProperty, m => m.ControlHeight + 6);
        this.Sized(KeyCaptureBox.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));
        this.Sized(KeyCaptureBox.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        BorderThickness = new Thickness(1);

        _text = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);

        Child = _text;

        this.Themed(BackgroundProperty, Palette.Keys.SurfaceSunken);
        Paint();

        PointerPressed += (_, e) =>
        {
            Focus();
            e.Handled = true;
        };
        GotFocus += (_, _) => Paint();
        LostFocus += (_, _) => Paint();
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    public event EventHandler<GestureChord>? Captured;

    public event EventHandler? CaptureCancelled;

    public void Show(string? gesture)
    {
        _shown = gesture;
        Paint();
    }

    public void Capture(ShortcutGesture gesture)
    {
        if (_capture.Chord(gesture) is { } chord) Captured?.Invoke(this, chord);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift) return;
        e.Handled = true;
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            CaptureCancelled?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (_capture.Chord(e.Key, e.KeyModifiers) is { } chord) Captured?.Invoke(this, chord);
    }

    private void Paint()
    {
        var hasText = _shown is { Length: > 0 };
        _text.Text = IsFocused
            ? hasText ? $"{_notation.Display(_shown)}" : _activePrompt
            : hasText ? _notation.Display(_shown) : _idlePrompt;
        Avalonia.Automation.AutomationProperties.SetName(this, _caption is null ? _text.Text : $"{_caption}: {_text.Text}");
        _text.FontWeight = hasText ? FontWeight.SemiBold : FontWeight.Normal;
        _text.Themed(TextBlock.ForegroundProperty, hasText ? Palette.Keys.TextPrimary : Palette.Keys.TextSecondary);
        this.Themed(BorderBrushProperty, IsFocused ? "PulseAccent" : Palette.Keys.FieldBorder);
        BorderThickness = new Thickness(IsFocused ? 2 : 1);
    }
}
