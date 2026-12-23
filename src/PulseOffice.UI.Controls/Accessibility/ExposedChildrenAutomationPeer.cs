using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Accessibility;

public sealed class ExposedChildrenAutomationPeer(Control owner, Func<Control, bool> exposes) : ControlAutomationPeer(owner)
{
    public void Refresh() => InvalidateChildren();

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() =>
        base.GetChildrenCore()?.Where(peer => peer is not ControlAutomationPeer child || exposes(child.Owner)).ToList();

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.None;

    protected override bool IsControlElementCore() => false;
}
