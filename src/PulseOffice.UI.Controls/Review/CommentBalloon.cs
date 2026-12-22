using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Review;

public sealed record CommentPlace(Control Host, Rect Target)
{
    public bool IsCommentBox { get; init; } = true;
}

public enum CommentBalloonKind
{
    New,
    Reply,
    Edit,
}

public sealed record CommentBalloonRequest(CommentPlace Anchor, CommentBalloonKind Kind)
{
    public string Text { get; init; } = string.Empty;

    public Func<IReadOnlyList<string>>? People { get; init; }
}

public interface ICommentBalloon
{
    bool IsOpen { get; }

    Task<string?> AskAsync(CommentBalloonRequest request, CancellationToken ct = default);

    void Show(CommentBalloonRequest request, Action<string> committed);

    void Commit();

    void Cancel();

    TextBox? Editor { get; }
}

public sealed class CommentBalloon(ITextCatalog texts, IMentionPickers? mentions = null, IDialogResultAdmission? admission = null, IReviewSource? reviews = null) : ICommentBalloon
{
    private const double Width = 260;

    private Popup? _popup;
    private TextBox? _editor;
    private bool _cancelled;

    public bool IsOpen => _popup?.IsOpen == true;

    public TextBox? Editor => _editor;

    public async Task<string?> AskAsync(CommentBalloonRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Cancel();
        var ticket = admission?.Open();
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = request.Anchor.Host;
        var editor = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 56,
            MaxHeight = 180,
            Text = request.Text,
            PlaceholderText = texts[$"comment.balloon.{request.Kind.ToString().ToLowerInvariant()}"],
        };
        Avalonia.Automation.AutomationProperties.SetName(editor, texts[$"comment.balloon.{request.Kind.ToString().ToLowerInvariant()}"]);
        if (mentions is not null && (request.People ?? (reviews is null ? null : () => reviews.People)) is { } people) mentions.Create().Attach(editor, people);
        var hint = new TextBlock { Text = texts["comment.balloon.hint"], TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var surface = new Border
        {
            BorderThickness = new Thickness(1),
            BoxShadow = BoxShadows.Parse("0 8 22 -6 #40101828"),
            Child = new StackPanel { Orientation = Orientation.Vertical, Children = { editor, hint } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall));
        var covers = request.Kind == CommentBalloonKind.Edit && request.Anchor.IsCommentBox && request.Anchor.Target is { Width: > 0, Height: > 0 };
        if (covers)
        {
            surface.Width = Math.Max(request.Anchor.Target.Width, 1);
            surface.MinHeight = request.Anchor.Target.Height;
        }
        else surface.Sized(Border.WidthProperty, m => m.Scaled(Width));
        surface.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceOverlay);
        surface.Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        var popup = new Popup
        {
            PlacementTarget = host,
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = covers ? PopupAnchor.TopLeft : PopupAnchor.BottomLeft,
            PlacementGravity = PopupGravity.BottomRight,
            PlacementConstraintAdjustment = PopupPositionerConstraintAdjustment.FlipY | PopupPositionerConstraintAdjustment.SlideX,
            PlacementRect = request.Anchor.Target,
            IsLightDismissEnabled = true,
            OverlayDismissEventPassThrough = true,
            Child = surface,
        };
        if (!covers) popup.Sized(Popup.VerticalOffsetProperty, m => m.SpacingSmall);
        editor.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key == Key.Escape) Cancel();
            else if (args.Key == Key.Enter && (args.KeyModifiers.HasFlag(KeyModifiers.Control) || args.KeyModifiers.HasFlag(KeyModifiers.Meta))) Commit();
            else return;
            args.Handled = true;
        }, RoutingStrategies.Tunnel);
        popup.Closed += (_, _) =>
        {
            var text = _cancelled ? null : editor.Text ?? string.Empty;
            if (ReferenceEquals(_popup, popup))
            {
                _popup = null;
                _editor = null;
            }
            ((ISetLogicalParent)popup).SetParent(null);
            completion.TrySetResult(text);
            host.Focus();
        };

        ((ISetLogicalParent)popup).SetParent(host);
        _cancelled = false;
        _popup = popup;
        _editor = editor;
        popup.IsOpen = true;
        Dispatcher.UIThread.Post(() =>
        {
            editor.Focus(NavigationMethod.Tab);
            editor.CaretIndex = editor.Text?.Length ?? 0;
        }, DispatcherPriority.Loaded);

        await using (ct.Register(() => Dispatcher.UIThread.Post(Cancel)))
        {
            var result = await completion.Task.ConfigureAwait(true);
            if (result is not null && ticket is not null && !ticket.Admits()) return null;
            return result?.Trim();
        }
    }

    public void Show(CommentBalloonRequest request, Action<string> committed)
    {
        ArgumentNullException.ThrowIfNull(committed);
        _ = DeliverAsync(request, committed);
    }

    private async Task DeliverAsync(CommentBalloonRequest request, Action<string> committed)
    {
        if (await AskAsync(request).ConfigureAwait(true) is { } text) committed(text);
    }

    public void Commit()
    {
        if (_popup is not { } popup) return;
        _cancelled = false;
        popup.IsOpen = false;
    }

    public void Cancel()
    {
        if (_popup is not { } popup) return;
        _cancelled = true;
        popup.IsOpen = false;
    }
}
