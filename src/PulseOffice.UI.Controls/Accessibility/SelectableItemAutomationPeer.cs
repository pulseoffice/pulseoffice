using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Accessibility;

public interface IAccessibleSelectable
{
    bool IsSelected { get; }

    void Select();
}

public sealed class SelectableItemAutomationPeer : ControlAutomationPeer, ISelectionItemProvider
{
    private readonly IAccessibleSelectable _item;
    private bool _selected;

    public SelectableItemAutomationPeer(Control owner, IAccessibleSelectable item) : base(owner)
    {
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _selected = item.IsSelected;
    }

    public bool IsSelected => _item.IsSelected;

    public ISelectionProvider? SelectionContainer => null;

    public void Select() => _item.Select();

    public void AddToSelection() => _item.Select();

    public void RemoveFromSelection()
    {
    }

    public void Refresh()
    {
        var now = _item.IsSelected;
        if (now == _selected) return;
        _selected = now;
        RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !now, now);
    }

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

    protected override string? GetNameCore()
    {
        var own = base.GetNameCore();
        if (!string.IsNullOrWhiteSpace(own)) return own;
        return Owner is Decorator { Child: { } child } ? AutomationProperties.GetName(child) : null;
    }
}
