namespace PulseOffice.UI.Commands;

public interface IRibbonContextualTabs
{
    SelectionKind? SelectionFor(string tab);
}

public sealed class RibbonContextualTabs(IReadOnlyList<(string Tab, SelectionKind Selection)> tabs) : IRibbonContextualTabs
{
    public static readonly RibbonContextualTabs None = new([]);

    public SelectionKind? SelectionFor(string tab)
    {
        ArgumentNullException.ThrowIfNull(tab);

        foreach (var (name, selection) in tabs)
            if (string.Equals(name, tab, StringComparison.Ordinal)) return selection;

        return null;
    }
}
