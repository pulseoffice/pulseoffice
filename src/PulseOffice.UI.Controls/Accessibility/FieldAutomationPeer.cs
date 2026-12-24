using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace PulseOffice.UI.Controls.Accessibility;

public sealed class FieldAutomationPeer(Control owner, bool namedByField) : ControlAutomationPeer(owner)
{
    private readonly HashSet<AutomationPeer> _presenters = [];

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

    protected override string GetClassNameCore() => string.Empty;

    protected override string? GetNameCore() => namedByField ? null : base.GetNameCore();

    protected override bool IsControlElementCore() => !namedByField;

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() =>
        base.GetChildrenCore() is { } children ? [.. children.SelectMany(Unwrapped)] : null;

    private IEnumerable<AutomationPeer> Unwrapped(AutomationPeer peer)
    {
        if (peer is not ControlAutomationPeer { Owner: ContentPresenter }) return [peer];
        if (_presenters.Add(peer)) peer.ChildrenChanged += (_, _) => InvalidateChildren();
        return peer.GetChildren().SelectMany(Unwrapped);
    }
}
