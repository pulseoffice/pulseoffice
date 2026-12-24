using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Notifications;

public sealed class NotificationToastHost : Panel
{
    private readonly INotificationCenter _center;
    private readonly IIconCatalog _icons;
    private readonly ITextCatalog _texts;
    private readonly INotificationActionRunner _runner;
    private readonly StackPanel _stack;
    private readonly Func<NotificationEntry, bool>? _shows;
    private readonly INotificationTranslation _translation;
    private readonly Dictionary<long, NotificationToastView> _views = [];
    private readonly Dictionary<long, UiLanguage> _posted = [];

    public NotificationToastHost(
        INotificationCenter center,
        IIconCatalog icons,
        ITextCatalog texts,
        INotificationActionRunner runner,
        Func<NotificationEntry, bool>? shows = null,
        INotificationTranslation? translation = null)
    {
        _center = center ?? throw new ArgumentNullException(nameof(center));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));

        _shows = shows;
        _translation = translation ?? new NotificationTranslation(texts);

        _stack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingLarge, 0, m.SpacingLarge, m.StatusBarHeight + m.SpacingMedium));

        Children.Add(_stack);
    }

    public IReadOnlyList<NotificationToastView> Toasts => [.. _stack.Children.OfType<NotificationToastView>()];

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _center.Changed += OnChanged;
        _texts.LanguageChanged += OnLanguageChanged;
        foreach (var entry in _center.Visible) Show(entry);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _center.Changed -= OnChanged;
        _texts.LanguageChanged -= OnLanguageChanged;
        _views.Clear();
        _stack.Children.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnChanged(object? sender, NotificationChange change)
    {
        if (Dispatcher.UIThread.CheckAccess()) Apply(change);
        else Dispatcher.UIThread.Post(() => Apply(change));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Translate();
        else Dispatcher.UIThread.Post(Translate);
    }

    private void Translate()
    {
        foreach (var view in _views.Values) view.Translate(_texts, MessageOf(view.Entry));
    }

    private string MessageOf(NotificationEntry entry) =>
        _translation.MessageOf(new NotificationRecord(entry.Notification, DateTimeOffset.MinValue, Language: _posted[entry.Id]));

    private void Apply(NotificationChange change)
    {
        if (VisualRoot is null) return;

        switch (change.Kind)
        {
            case NotificationChangeKind.Added:
                Show(change.Entry);
                break;
            case NotificationChangeKind.Bumped:
                if (_views.TryGetValue(change.Entry.Id, out var bumped)) _ = bumped.ShakeAsync();
                else Show(change.Entry);
                break;
            case NotificationChangeKind.Removed:
                Hide(change.Entry.Id);
                break;
        }
    }

    private void Show(NotificationEntry entry)
    {
        if (_views.ContainsKey(entry.Id) || _shows?.Invoke(entry) == false) return;

        var alreadyPosted = !_posted.TryAdd(entry.Id, _texts.Language);
        var view = new NotificationToastView(entry, _icons, _texts);
        if (alreadyPosted) view.Translate(_texts, MessageOf(entry));
        view.PointerEntered += (_, _) => _center.SetHovered(entry.Id, true);
        view.PointerExited += (_, _) => _center.SetHovered(entry.Id, false);
        view.CloseRequested += (_, _) => _center.Dismiss(entry.Id);
        view.ActionRequested += (_, action) =>
        {
            _center.Dismiss(entry.Id);
            _runner.Run(action);
        };

        _views[entry.Id] = view;
        _stack.Children.Add(view);
        Dispatcher.UIThread.Post(view.Enter, DispatcherPriority.Render);
    }

    private void Hide(long id)
    {
        _posted.Remove(id);
        if (!_views.Remove(id, out var view)) return;

        view.IsHitTestVisible = false;
        view.Leave();
        DispatcherTimer.RunOnce(() => _stack.Children.Remove(view), NotificationToastView.LeaveDuration);
    }
}
