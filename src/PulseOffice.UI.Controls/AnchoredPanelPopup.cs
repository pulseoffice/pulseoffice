using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed record AnchoredPanelRequest(Control Host, Rect Anchor, string AccessibleName)
{
    public double Width { get; init; } = 320;

    public double MaximumHeight { get; init; } = 560;
}

public interface IAnchoredPanelPopup
{
    bool IsOpen { get; }

    Task<object?> ShowAsync(AnchoredPanelRequest request, IDialogContent content, CancellationToken ct = default);

    void Close();
}

public sealed class AnchoredPanelPopup : IAnchoredPanelPopup
{
    private Popup? _popup;

    public bool IsOpen => _popup?.IsOpen == true;

    public Task<object?> ShowAsync(AnchoredPanelRequest request, IDialogContent content, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (content is not Control body) throw new ArgumentException("The panel content must be a control.", nameof(content));
        Close();

        var answer = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var layout = new DockPanel { LastChildFill = true };
        if (content is IDialogFooterOwner { Footer: { } footer })
        {
            DockPanel.SetDock(footer, Dock.Bottom);
            footer.Sized(Control.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
            layout.Children.Add(footer);
        }
        layout.Children.Add(new ScrollViewer
        {
            Content = body,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        });

        var surface = new Border
        {
            MaxHeight = RoomFor(request),
            BorderThickness = new Thickness(1),
            BoxShadow = BoxShadows.Parse("0 10 28 -8 #50101828"),
            Child = layout,
            HorizontalAlignment = HorizontalAlignment.Left,
        }
            .Sized(Border.WidthProperty, m => m.Scaled(request.Width))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft));
        surface.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceOverlay);
        surface.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        AutomationProperties.SetName(surface, request.AccessibleName);

        var popup = new Popup
        {
            PlacementTarget = request.Host,
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.BottomLeft,
            PlacementGravity = PopupGravity.BottomRight,
            PlacementConstraintAdjustment = PopupPositionerConstraintAdjustment.FlipY | PopupPositionerConstraintAdjustment.SlideX | PopupPositionerConstraintAdjustment.ResizeY,
            PlacementRect = request.Anchor,
            IsLightDismissEnabled = true,
            Child = surface,
        };

        void Finish(object? result)
        {
            if (!answer.TrySetResult(result)) return;
            if (popup.IsOpen) popup.IsOpen = false;
        }

        content.Completed += (_, result) => Finish(result);
        surface.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Finish(null);
            }
            else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && !AcceptsReturn(e.Source) && DefaultButton(surface) is { IsEnabled: true } button)
            {
                e.Handled = true;
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }, RoutingStrategies.Tunnel);

        var registration = ct.Register(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => Finish(null)));
        popup.Closed += (_, _) =>
        {
            registration.Dispose();
            if (ReferenceEquals(_popup, popup)) _popup = null;
            ((ISetLogicalParent)popup).SetParent(null);
            answer.TrySetResult(null);
            request.Host.Focus();
        };

        ((ISetLogicalParent)popup).SetParent(request.Host);
        _popup = popup;
        popup.IsOpen = true;
        if (!FocusFirst(content, surface))
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(_popup, popup)) FocusFirst(content, surface);
            }, Avalonia.Threading.DispatcherPriority.Loaded);
        return answer.Task;
    }

    private bool FocusFirst(IDialogContent content, Control surface)
    {
        var first = content is IDialogInitialFocus { InitialFocus: { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } chosen }
            ? chosen
            : surface.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(element => element.Focusable && element.IsEffectivelyEnabled);
        return first?.Focus(NavigationMethod.Tab) == true && first.IsFocused;
    }

    private static double RoomFor(AnchoredPanelRequest request)
    {
        var scaled = request.MaximumHeight * InterfaceMetrics.GetCurrent(request.Host).DialogScale;
        if (TopLevel.GetTopLevel(request.Host) is not { } top
            || request.Host.TranslatePoint(request.Anchor.TopLeft, top) is not { } above
            || request.Host.TranslatePoint(request.Anchor.BottomLeft, top) is not { } below) return scaled;
        var room = Math.Max(top.Bounds.Height - below.Y, above.Y) - 8;
        return Math.Clamp(room, Math.Min(scaled, 160), scaled);
    }

    public void Close()
    {
        if (_popup is { } popup) popup.IsOpen = false;
    }

    private static bool AcceptsReturn(object? source) => source is TextBox { AcceptsReturn: true } or ComboBox { IsDropDownOpen: true };

    private static Button? DefaultButton(Visual surface) =>
        surface.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsDefault && button.IsEffectivelyVisible);
}
