using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ExpanderAccordion
{
    private readonly List<Expander> _members = [];

    public IReadOnlyList<Expander> Members => _members;

    public Expander? Open => _members.FirstOrDefault(member => member.IsExpanded);

    public Expander Add(Expander expander)
    {
        ArgumentNullException.ThrowIfNull(expander);
        if (expander.IsExpanded && Open is not null) expander.IsExpanded = false;
        _members.Add(expander);
        expander.PropertyChanged += (_, change) =>
        {
            if (change.Property == Expander.IsExpandedProperty && expander.IsExpanded) CollapseAllBut(expander);
        };
        return expander;
    }

    private void CollapseAllBut(Expander kept)
    {
        foreach (var member in _members)
            if (!ReferenceEquals(member, kept) && member.IsExpanded) member.IsExpanded = false;
    }
}
