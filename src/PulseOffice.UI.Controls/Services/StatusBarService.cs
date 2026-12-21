using System.ComponentModel;
using System.Runtime.CompilerServices;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.UI.Controls.Services;

public enum StatusSegmentKind
{
    Transient,

    Contextual,

    Permanent,
}

public sealed record StatusSegmentState(string Text, string? Tooltip, bool IsVisible, string? AccessibleName)
{
    public static StatusSegmentState Of(StatusSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        return new(segment.Text, segment.Tooltip, segment.IsVisible, segment.AccessibleName);
    }
}

public sealed record StatusSegmentOption(string Label, Func<bool> IsChecked, Action Toggle);

public sealed class StatusSegment(string id, StatusSegmentKind kind) : INotifyPropertyChanged
{
    private string _text = string.Empty;
    private string? _tooltip;
    private bool _isVisible = true;
    private string? _accessibleName;

    public string Id { get; } = id;
    public StatusSegmentKind Kind { get; } = kind;

    public string Text
    {
        get => _text;
        set => Set(ref _text, value);
    }

    public string? Tooltip
    {
        get => _tooltip;
        set => Set(ref _tooltip, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => Set(ref _isVisible, value);
    }

    public ModuleKind? Module { get; set; }

    public string? CommandId { get; set; }

    public Func<string, bool>? Accept { get; set; }

    public string? AccessibleName
    {
        get => _accessibleName;
        set => Set(ref _accessibleName, value);
    }

    public IReadOnlyList<StatusSegmentOption> Options { get; set; } = [];

    public event EventHandler? FocusRequested;

    public void RequestFocus() => FocusRequested?.Invoke(this, EventArgs.Empty);

    public event PropertyChangedEventHandler? PropertyChanged;

    public event PropertyChangedEventHandler? Written;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        var same = EqualityComparer<T>.Default.Equals(field, value);
        field = value;
        Written?.Invoke(this, new PropertyChangedEventArgs(name));
        if (same) return;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

public sealed class BackgroundActivity(string id, string description, CancellationTokenSource? cancellation)
    : INotifyPropertyChanged
{
    private double _progress;
    private string _description = description;

    public string Id { get; } = id;

    public string Description
    {
        get => _description;
        set
        {
            _description = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Description)));
        }
    }

    public double Progress
    {
        get => _progress;
        set
        {
            _progress = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Progress)));
        }
    }

    public bool CanCancel => cancellation is not null;

    public string? CancelText { get; init; }

    public void Cancel() => cancellation?.Cancel();

    public event PropertyChangedEventHandler? PropertyChanged;
}

public interface IStatusBarService
{
    IReadOnlyList<StatusSegment> Segments { get; }
    IReadOnlyList<BackgroundActivity> Activities { get; }

    event EventHandler? Changed;

    ModuleKind ActiveModule { get => ModuleKind.Shell; set { } }

    bool IsShown(StatusSegment segment) => segment.IsVisible;

    StatusSegment Register(string id, StatusSegmentKind kind);
    StatusSegment Register(string id, StatusSegmentKind kind, ModuleKind module)
    {
        var segment = Register(id, kind);
        segment.Module = module;
        return segment;
    }
    void Remove(string id);

    IDisposable WritingFor(object? window) => new StatusWritingScope(null);

    StatusSegmentState StateIn(object? window, StatusSegment segment) => StatusSegmentState.Of(segment);

    bool IsShownIn(object? window, StatusSegment segment) => IsShown(segment);

    void Report(string message, TimeSpan? duration = null);

    void DismissTransient();

    void Report(Notification notification);

    void Report(string message, NotificationSeverity severity, NotificationAction? action = null);

    BackgroundActivity BeginActivity(string description, CancellationTokenSource? cancellation = null, string? cancelText = null);
    void EndActivity(BackgroundActivity activity);
}

public sealed class StatusWritingScope(Action? release) : IDisposable
{
    private Action? _release = release;

    public void Dispose()
    {
        var release = _release;
        _release = null;
        release?.Invoke();
    }
}

public sealed class StatusBarService(TimeProvider time, INotificationCenter notifications, INotificationHistory history) : IStatusBarService, IDisposable
{
    public void Dispose()
    {
        lock (_gate)
        {
            ++_transientGeneration;
            _transientTimer?.Dispose();
            _transientTimer = null;
        }
    }

    private const string TransientSegmentId = "shell.transient";
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(6);

    private readonly List<StatusSegment> _segments = [];
    private readonly List<BackgroundActivity> _activities = [];
    private readonly Lock _gate = new();
    private ITimer? _transientTimer;
    private long _transientGeneration;

    public event EventHandler? Changed;

    private ModuleKind _activeModule;

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, WindowStatus> _windows = new();
    private object? _writer;

    public ModuleKind ActiveModule
    {
        get => _activeModule;
        set
        {
            var recorded = false;
            if (_writer is { } writer)
                lock (_gate)
                {
                    var window = _windows.GetOrCreateValue(writer);
                    recorded = window.Module != value;
                    window.Module = value;
                }
            if (_activeModule == value && !recorded) return;
            _activeModule = value;
            Announce();
        }
    }

    public bool IsShown(StatusSegment segment) =>
        segment.IsVisible && (segment.Module is not { } module || module == _activeModule);

    public IDisposable WritingFor(object? window)
    {
        var previous = _writer;
        _writer = window;
        return new StatusWritingScope(() => _writer = previous);
    }

    public StatusSegmentState StateIn(object? window, StatusSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        lock (_gate)
            return window is not null && segment.Kind != StatusSegmentKind.Transient && _windows.TryGetValue(window, out var status)
                && status.Segments.TryGetValue(segment, out var state)
                ? state
                : StatusSegmentState.Of(segment);
    }

    public bool IsShownIn(object? window, StatusSegment segment)
    {
        if (!StateIn(window, segment).IsVisible) return false;
        if (segment.Module is not { } module) return true;
        lock (_gate)
            return module == (window is not null && _windows.TryGetValue(window, out var status) && status.Module is { } own ? own : _activeModule);
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e) => Announce();

    private void OnSegmentWritten(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not StatusSegment { Kind: not StatusSegmentKind.Transient } segment || _writer is not { } writer) return;
        var shared = StatusSegmentState.Of(segment);
        lock (_gate)
        {
            var states = _windows.GetOrCreateValue(writer).Segments;
            var known = states.TryGetValue(segment, out var shown);
            var next = known ? Written(shown!, shared, e.PropertyName) : shared;
            if (known && next == shown) return;
            states[segment] = next;
        }
        Announce();
    }

    private StatusSegmentState Written(StatusSegmentState shown, StatusSegmentState shared, string? property) => property switch
    {
        nameof(StatusSegment.Text) => shown with { Text = shared.Text },
        nameof(StatusSegment.Tooltip) => shown with { Tooltip = shared.Tooltip },
        nameof(StatusSegment.IsVisible) => shown with { IsVisible = shared.IsVisible },
        nameof(StatusSegment.AccessibleName) => shown with { AccessibleName = shared.AccessibleName },
        _ => shared,
    };

    private sealed class WindowStatus
    {
        public Dictionary<StatusSegment, StatusSegmentState> Segments { get; } = new(ReferenceEqualityComparer.Instance);

        public ModuleKind? Module { get; set; }
    }

    private void Announce() => Changed?.Invoke(this, EventArgs.Empty);

    public IReadOnlyList<StatusSegment> Segments
    {
        get
        {
            lock (_gate) return [.. _segments];
        }
    }

    public IReadOnlyList<BackgroundActivity> Activities
    {
        get
        {
            lock (_gate) return [.. _activities];
        }
    }

    public StatusSegment Register(string id, StatusSegmentKind kind)
    {
        StatusSegment segment;
        lock (_gate)
        {
            if (_segments.FirstOrDefault(s => s.Id == id) is { } existing) return existing;

            segment = new StatusSegment(id, kind);
            segment.PropertyChanged += OnItemChanged;
            segment.Written += OnSegmentWritten;
            _segments.Add(segment);
        }

        Announce();
        return segment;
    }

    public void Remove(string id)
    {
        lock (_gate)
        {
            if (_segments.FirstOrDefault(s => s.Id == id) is not { } segment) return;

            _segments.Remove(segment);
            segment.PropertyChanged -= OnItemChanged;
            segment.Written -= OnSegmentWritten;
        }

        Announce();
    }

    public void Report(string message, NotificationSeverity severity, NotificationAction? action = null) =>
        Report(new Notification(message, severity, action));

    public void Report(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        if (string.IsNullOrWhiteSpace(notification.Message)) return;

        Show(notification.Message, null);
        history.Record(notification);
        if (notification.IsProminent) notifications.Post(notification);
    }

    public void Report(string message, TimeSpan? duration = null)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        Show(message, duration);
        history.Record(new Notification(message, NotificationSeverity.Info));
    }

    private void Show(string message, TimeSpan? duration)
    {
        var segment = Register(TransientSegmentId, StatusSegmentKind.Transient);
        segment.Text = message;
        segment.IsVisible = true;

        var due = duration is { } requested && requested > TimeSpan.Zero ? requested : DefaultDuration;

        lock (_gate)
        {
            var generation = ++_transientGeneration;
            _transientTimer?.Dispose();
            _transientTimer = time.CreateTimer(
                _ => Expire(segment, generation),
                state: null,
                dueTime: due,
                period: Timeout.InfiniteTimeSpan);
        }
    }

    public void DismissTransient()
    {
        StatusSegment? segment;
        lock (_gate)
        {
            ++_transientGeneration;
            _transientTimer?.Dispose();
            _transientTimer = null;
            segment = _segments.FirstOrDefault(s => s.Id == TransientSegmentId);
        }

        if (segment is not null) segment.IsVisible = false;
    }

    private void Expire(StatusSegment segment, long generation)
    {
        lock (_gate)
        {
            if (generation != _transientGeneration) return;
        }

        segment.IsVisible = false;
    }

    public BackgroundActivity BeginActivity(string description, CancellationTokenSource? cancellation = null, string? cancelText = null)
    {
        var activity = new BackgroundActivity(Guid.NewGuid().ToString("N"), description, cancellation) { CancelText = cancelText };
        activity.PropertyChanged += OnItemChanged;

        lock (_gate) _activities.Add(activity);
        Announce();

        return activity;
    }

    public void EndActivity(BackgroundActivity activity)
    {
        lock (_gate)
        {
            if (!_activities.Remove(activity)) return;
        }

        activity.PropertyChanged -= OnItemChanged;
        Announce();
    }
}
