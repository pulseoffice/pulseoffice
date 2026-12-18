using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Panels;

public interface ISidePanelDialogs
{
    Task<T?> ShowAsync<T>(string key, IDialogContent content, CancellationToken ct) where T : class;

    Task<T?> ShowAsync<T>(string key, IDialogContent content, CancellationToken ct, string? returnTo) where T : class =>
        ShowAsync<T>(key, content, ct);
}

public sealed class SidePanelDialogs(ISidePanelHost host) : ISidePanelDialogs
{
    public Task<T?> ShowAsync<T>(string key, IDialogContent content, CancellationToken ct) where T : class =>
        ShowAsync<T>(key, content, ct, null);

    public async Task<T?> ShowAsync<T>(string key, IDialogContent content, CancellationToken ct, string? returnTo) where T : class
    {
        ArgumentNullException.ThrowIfNull(content);
        var page = new SidePanelDialogPage(content);
        var finished = new TaskCompletionSource<object?>();
        page.Finished += (_, value) => finished.TrySetResult(value);
        host.Register(new SidePanelPage(key, () => page));
        host.Show(key);
        await using var registration = ct.Register(() => finished.TrySetResult(null)).ConfigureAwait(true);
        var result = await finished.Task.ConfigureAwait(true);
        page.Detach();
        var returned = page.ClosedByContent && host.IsOpen && returnTo is not null && host.Pages.Contains(returnTo);
        if (returned) host.Show(returnTo!);
        host.Unregister(key);
        if (page.ClosedByContent && !returned && host.IsOpen) host.Close();
        return result as T;
    }
}

public sealed class SidePanelDialogPage : UserControl
{
    private readonly IDialogContent _content;
    private bool _done;
    private IInputElement? _returnFocus;
    private TopLevel? _top;

    public SidePanelDialogPage(IDialogContent content)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        var body = new DockPanel();
        if (content is IDialogFooterOwner { Footer: { } footer })
        {
            footer.Margin = new Thickness(0, 8, 0, 0);
            DockPanel.SetDock(footer, Dock.Bottom);
            body.Children.Add(footer);
        }
        body.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = content as Control,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        });
        Content = body;
        content.Completed += OnCompleted;
        DetachedFromVisualTree += (_, _) =>
        {
            Finish(null, byContent: false);
            ReturnFocus();
        };
        AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(FocusInside, Avalonia.Threading.DispatcherPriority.Loaded);
        KeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape || _content.KeepsEscape(args.Source)) return;
            args.Handled = true;
            Finish(null, byContent: true);
        };
    }

    public event EventHandler<object?>? Finished;

    public void FocusInside()
    {
        if (_done || IsKeyboardFocusWithin || VisualRoot is null) return;
        _top = TopLevel.GetTopLevel(this);
        _returnFocus = _top?.FocusManager?.GetFocusedElement();
        var chosen = _content is IDialogInitialFocus { InitialFocus: { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } initial } ? initial : null;
        var first = chosen ?? Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(this).OfType<InputElement>()
            .FirstOrDefault(element => element.Focusable && element.IsEffectivelyEnabled && element.IsEffectivelyVisible && element is not ScrollViewer);
        if (first?.Focus(NavigationMethod.Tab) == true) return;
        Focusable = true;
        Focus();
    }

    private void ReturnFocus()
    {
        if (_returnFocus is not Visual target || TopLevel.GetTopLevel(target) is null || _top?.FocusManager is not { } focus) return;
        var current = focus.GetFocusedElement() as Visual;
        if (current is not null && TopLevel.GetTopLevel(current) is not null && !ReferenceEquals(current, this) && !Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(this, current)) return;
        (target as IInputElement)?.Focus();
    }

    public bool ClosedByContent { get; private set; }

    public void Detach() => _content.Completed -= OnCompleted;

    private void OnCompleted(object? sender, object? value) => Finish(value, byContent: true);

    private void Finish(object? value, bool byContent)
    {
        if (_done) return;
        _done = true;
        ClosedByContent = byContent;
        Finished?.Invoke(this, value);
    }
}
