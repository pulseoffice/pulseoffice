namespace PulseOffice.UI.Controls.Search;

public sealed class TargetFindPanelSource(
    Func<IFindReplaceTarget?> target,
    Action<FindRequest>? highlight = null, Action? clearHighlights = null) : IFindPanelSource
{
    public IFindReplaceTarget? Target() => target();

    public void Highlight(FindRequest request) => highlight?.Invoke(request);

    public void ClearHighlights() => clearHighlights?.Invoke();
}

public interface IFindPanelPages
{
    void Show(ISidePanelHost panel, bool replace = false);

    string LastQuery => string.Empty;
}

public sealed class FindPanelPages(PulseOffice.Localization.ITextCatalog texts, IFindPanelSource source) : IFindPanelPages
{
    public const string Key = "find";

    public string LastQuery { get; private set; } = string.Empty;

    public void Show(ISidePanelHost panel, bool replace = false)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (panel.Pages.Contains(Key)) panel.Unregister(Key);
        panel.Register(new SidePanelPage(Key, () => new FindPanelView(source, texts, initialQuery: LastQuery, queryChanged: query => LastQuery = query, replaceUnfolded: replace)));
        panel.Show(Key);
    }
}
