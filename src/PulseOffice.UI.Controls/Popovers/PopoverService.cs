using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Popovers;

public interface IPopoverService
{
    Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default);
}

public sealed class PopoverService(
    IDialogService dialogs, IPromptAnchor anchor, ITextCatalog texts, IDialogResultAdmission? admission = null) : IPopoverService
{
    public async Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(options);
        if (anchor.Recent() is not { } beside) return await dialogs.ShowAsync<TResult>(content, options, ct).ConfigureAwait(true);

        var ticket = admission?.Open();
        var completion = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var frame = Frame(content, options);
        frame.AddHandler(InputElement.KeyDownEvent, ConfirmWithEnter, RoutingStrategies.Bubble);
        var flyout = new Flyout
        {
            Placement = PlacementBeside(beside),
            ShowMode = FlyoutShowMode.Standard,
            Content = frame,
            FlyoutPresenterTheme = UnboundedPresenter(beside),
        };
        void Finish(object? result)
        {
            completion.TrySetResult(result);
            if (flyout.IsOpen) flyout.Hide();
        }
        void Completed(object? sender, object? result) => Finish(result);
        void Escape(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !options.CanCancelWithEscape) return;
            e.Handled = true;
            Finish(null);
        }
        if (content is IDialogContent dialogContent) dialogContent.Completed += Completed;
        content.AddHandler(InputElement.KeyDownEvent, Escape, RoutingStrategies.Tunnel);
        if (anchor.RecentSpot() is { } spot) AtSpot(flyout, beside, spot);
        flyout.Closed += (_, _) => completion.TrySetResult(null);
        flyout.ShowAt(beside);
        Dispatcher.UIThread.Post(() => FocusFirstField(content), DispatcherPriority.Loaded);

        try
        {
            await using (ct.Register(() => Dispatcher.UIThread.Post(() => Finish(null))))
            {
                var result = await completion.Task.ConfigureAwait(true);
                if (result is not null && ticket is not null && !ticket.Admits()) return default;
                return result is TResult typed ? typed : default;
            }
        }
        finally
        {
            if (content is IDialogContent unsubscribe) unsubscribe.Completed -= Completed;
            content.RemoveHandler(InputElement.KeyDownEvent, Escape);
        }
    }

    private static ControlTheme? UnboundedPresenter(Control beside)
    {
        if (!beside.TryFindResource(typeof(FlyoutPresenter), beside.ActualThemeVariant, out var found) || found is not ControlTheme standard) return null;
        return new ControlTheme(typeof(FlyoutPresenter))
        {
            BasedOn = standard,
            Setters =
            {
                new Setter(Layoutable.MaxWidthProperty, double.PositiveInfinity),
                new Setter(Layoutable.MaxHeightProperty, double.PositiveInfinity),
            },
        };
    }

    private static void AtSpot(Flyout flyout, Control beside, Point spot)
    {
        flyout.Placement = PlacementMode.AnchorAndGravity;
        flyout.PlacementAnchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.TopLeft;
        flyout.PlacementGravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight;
        flyout.HorizontalOffset = TopLevel.GetTopLevel(beside)?.IsMirrored() != true ? spot.X
            : beside.IsMirrored() ? -spot.X : spot.X - beside.Bounds.Width;
        flyout.VerticalOffset = spot.Y;
    }

    private static PlacementMode PlacementBeside(Control beside) =>
        TopLevel.GetTopLevel(beside) is { } window && beside.AreaIn(window) is { } area
            ? PopoverPlacement.For(window.IsMirrored() ? area.WithX(window.Bounds.Width - area.Right) : area, window.Bounds.Size)
            : PlacementMode.BottomEdgeAlignedLeft;

    private Control Frame(Control content, DialogOptions options)
    {
        var title = new TextBlock
        {
            Text = options.Headline(texts),
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        var body = new StackPanel { Children = { title, content } }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium).Sized(StackPanel.MaxWidthProperty, m => Math.Max(280, options.PreferredWidth) * m.DialogScale);
        if (content is IDialogFooterOwner { Footer: { } footer }) body.Children.Add(footer);
        Avalonia.Automation.AutomationProperties.SetName(body, title.Text ?? string.Empty);
        if (options.AccessibleDescription is { } description) Avalonia.Automation.AutomationProperties.SetHelpText(body, description);
        return new Border { Child = body, HorizontalAlignment = HorizontalAlignment.Stretch }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium));
    }

    private static void ConfirmWithEnter(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || sender is not Control frame) return;
        if (e.Source is Button || e.Source is ComboBox { IsDropDownOpen: true }) return;
        if (frame.GetLogicalDescendants().OfType<Button>().FirstOrDefault(button => button is { IsDefault: true, IsEffectivelyEnabled: true }) is not { } confirm) return;
        e.Handled = true;
        confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void FocusFirstField(Control content)
    {
        if (FirstField(content) is not { } field) return;
        field.Focus();
        if (field is TextBox { AcceptsReturn: false } box) box.SelectAll();
    }

    private static InputElement? FirstField(Control content) =>
        content.GetLogicalDescendants().OfType<InputElement>().FirstOrDefault(element => element.Focusable && element.IsEffectivelyEnabled && element is TextBox or NumericUpDown or ComboBox or ListBox or RadioButton or Avalonia.Controls.Primitives.ToggleButton);
}

public static class PopoverPlacement
{
    public static PlacementMode For(Rect anchor, Size window)
    {
        var below = anchor.Center.Y <= window.Height / 2;
        var fromLeft = anchor.Center.X <= window.Width / 2;
        return (below, fromLeft) switch
        {
            (true, true) => PlacementMode.BottomEdgeAlignedLeft,
            (true, false) => PlacementMode.BottomEdgeAlignedRight,
            (false, true) => PlacementMode.TopEdgeAlignedLeft,
            _ => PlacementMode.TopEdgeAlignedRight,
        };
    }
}
