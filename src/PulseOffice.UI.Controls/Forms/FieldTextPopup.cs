using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace PulseOffice.UI.Controls.Forms;

public sealed record FieldText(string Text, bool MultiLine = false, int MaximumLength = 0, char? PasswordCharacter = null);

public interface IFieldTextPopup
{
    bool IsOpen { get; }

    void Show(Control host, Rect field, FieldText text, Action<string> typed);
}

public sealed class FieldTextPopup : IFieldTextPopup
{
    private const double MinimumWidth = 60;

    public const double FieldFontSize = 12;

    private Popup? _popup;

    public bool IsOpen => _popup?.IsOpen == true;

    public TextBox? Box { get; private set; }

    public Rect? Field => _popup?.PlacementRect;

    public void Show(Control host, Rect field, FieldText text, Action<string> typed)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(typed);
        if (_popup is { } open) open.IsOpen = false;

        var box = new TextBox
        {
            Text = text.Text,
            Width = Math.Max(MinimumWidth, field.Width),
            MinHeight = 0,
            Height = field.Height,
            Padding = new Thickness(6, 2),
            FontSize = FieldFontSize,
            AcceptsReturn = text.MultiLine,
            VerticalContentAlignment = text.MultiLine ? VerticalAlignment.Top : VerticalAlignment.Center,
            MaxLength = text.MaximumLength,
            PasswordChar = text.PasswordCharacter ?? default,
        };
        var popup = new Popup
        {
            PlacementTarget = host,
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = PopupGravity.BottomRight,
            PlacementRect = field,
            IsLightDismissEnabled = true,
            OverlayDismissEventPassThrough = true,
            Child = box,
        };
        var cancelled = false;

        box.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            var commits = e.Key == Key.Tab || (e.Key == Key.Enter && (!text.MultiLine || e.KeyModifiers.HasFlag(KeyModifiers.Control)));
            if (e.Key != Key.Escape && !commits) return;
            cancelled = e.Key == Key.Escape;
            e.Handled = true;
            popup.IsOpen = false;
        }, RoutingStrategies.Tunnel);
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_popup, popup))
            {
                _popup = null;
                Box = null;
            }
            ((ISetLogicalParent)popup).SetParent(null);
            var value = box.Text ?? string.Empty;
            if (!cancelled && value != text.Text && host.IsAttachedToVisualTree()) typed(value);
        };

        ((ISetLogicalParent)popup).SetParent(host);
        _popup = popup;
        Box = box;
        popup.IsOpen = true;
        box.Focus();
        box.SelectAll();
    }
}
