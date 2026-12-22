using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Tabs;

public interface ITabStripAccess
{
    int TabCount { get; }

    string TabTitle(int index);

    bool IsTabSelected(int index);

    bool IsTabShown(int index);

    void ChooseTab(int index);

    Rect? BoundsOf(int index);
}

public sealed class TabStripAutomationPeer(Control owner, ITabStripAccess tabs) : ControlAutomationPeer(owner)
{
    private readonly List<TabAutomationPeer> _tabs = [];

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Tab;

    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore()
    {
        while (_tabs.Count < tabs.TabCount) _tabs.Add(new TabAutomationPeer(this, tabs, _tabs.Count));
        if (_tabs.Count > tabs.TabCount) _tabs.RemoveRange(tabs.TabCount, _tabs.Count - tabs.TabCount);
        return [.. _tabs.Where(tab => tabs.IsTabShown(tab.Index))];
    }

    public void Refresh() => InvalidateChildren();

    public Rect TabBounds(int index) =>
        tabs.BoundsOf(index) is { } local && TopLevel.GetTopLevel(Owner) is Visual root && Owner.TransformToVisual(root) is { } matrix
            ? local.TransformToAABB(matrix)
            : default;
}

public sealed class TabAutomationPeer(TabStripAutomationPeer strip, ITabStripAccess tabs, int index) : AutomationPeer, ISelectionItemProvider
{
    private AutomationPeer? _parent = strip;

    public int Index => index;

    public bool IsSelected => index < tabs.TabCount && tabs.IsTabSelected(index);

    public ISelectionProvider? SelectionContainer => null;

    public void Select()
    {
        if (index < tabs.TabCount) tabs.ChooseTab(index);
    }

    public void AddToSelection() => Select();

    public void RemoveFromSelection()
    {
    }

    protected override void BringIntoViewCore()
    {
    }

    protected override string? GetAcceleratorKeyCore() => null;

    protected override string? GetAccessKeyCore() => null;

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;

    protected override string? GetAutomationIdCore() => null;

    protected override Rect GetBoundingRectangleCore() => strip.TabBounds(index);

    protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore() => [];

    protected override string GetClassNameCore() => string.Empty;

    protected override AutomationPeer? GetLabeledByCore() => null;

    protected override string? GetNameCore() => index < tabs.TabCount ? tabs.TabTitle(index) : null;

    protected override AutomationPeer? GetParentCore() => _parent;

    protected override bool HasKeyboardFocusCore() => false;

    protected override bool IsContentElementCore() => true;

    protected override bool IsControlElementCore() => true;

    protected override bool IsEnabledCore() => true;

    protected override bool IsKeyboardFocusableCore() => false;

    protected override void SetFocusCore()
    {
    }

    protected override bool ShowContextMenuCore() => false;

    protected override bool TrySetParent(AutomationPeer? parent)
    {
        _parent = parent;
        return true;
    }
}
