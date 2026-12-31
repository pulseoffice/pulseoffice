using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Accessibility;

public interface ILiveAnnouncements
{
    IDisposable Attach();

    void Announce(Control region);
}

public sealed class LiveAnnouncements(IHostSystem host) : ILiveAnnouncements
{
    private static readonly TimeSpan Kept = TimeSpan.FromSeconds(2);

    private readonly HashSet<Control> _waiting = [];
    private ClassHandlerSubscription? _subscription;

    public IDisposable Attach()
    {
        if (_subscription is { IsActive: true }) return _subscription;
        if (host.Kind != HostSystemKind.Linux) return _subscription = new ClassHandlerSubscription(() => _subscription = null);
        return _subscription = new ClassHandlerSubscription(() => _subscription = null,
            AutomationProperties.LiveSettingProperty.Changed.AddClassHandler<Control>((region, _) =>
            {
                region.Loaded -= Appeared;
                if (IsLive(region)) region.Loaded += Appeared;
            }),
            TextBlock.TextProperty.Changed.AddClassHandler<TextBlock>((region, _) => Wait(region)),
            AutomationProperties.NameProperty.Changed.AddClassHandler<Control>((region, _) => Wait(region)),
            AutomationProperties.ItemStatusProperty.Changed.AddClassHandler<Control>((region, _) => Wait(region)),
            Visual.IsVisibleProperty.Changed.AddClassHandler<Control>((region, _) => Wait(region)));
    }

    public void Announce(Control region)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (!region.IsEffectivelyVisible || Window(region) is not { } window || Words(region) is not { Length: > 0 } words) return;
        AutomationProperties.SetHelpText(window, null);
        AutomationProperties.SetHelpText(window, words);
        DispatcherTimer.RunOnce(() =>
        {
            if (AutomationProperties.GetHelpText(window) == words) AutomationProperties.SetHelpText(window, null);
        }, Kept);
    }

    private static bool IsLive(Control region) => AutomationProperties.GetLiveSetting(region) != AutomationLiveSetting.Off;

    private static string? Words(Control region) =>
        AutomationProperties.GetItemStatus(region) is { Length: > 0 } status ? status
        : region is TextBlock { Text: { Length: > 0 } text } ? text
        : AutomationProperties.GetName(region) is { Length: > 0 } name ? name
        : string.Join(", ", region.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(block.Text)).Select(block => block.Text));

    private static TopLevel? Window(Control region)
    {
        var top = TopLevel.GetTopLevel(region);
        while (top is PopupRoot { ParentTopLevel: { } parent }) top = parent;
        return top;
    }

    private void Appeared(object? sender, RoutedEventArgs e)
    {
        if (sender is Control region) Wait(region);
    }

    private void Wait(Control region)
    {
        if (!IsLive(region) || !region.IsLoaded || !_waiting.Add(region)) return;
        Dispatcher.UIThread.Post(() =>
        {
            _waiting.Remove(region);
            Announce(region);
        }, DispatcherPriority.Background);
    }
}
