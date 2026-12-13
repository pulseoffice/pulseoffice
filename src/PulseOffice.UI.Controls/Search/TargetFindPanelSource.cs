namespace PulseOffice.UI.Controls.Search;

public sealed class TargetFindPanelSource(
    Func<IFindReplaceTarget?> target, Func<string, Task> openReplace,
    Action<FindRequest>? highlight = null, Action? clearHighlights = null) : IFindPanelSource
{
    public IFindReplaceTarget? Target() => target();

    public void Highlight(FindRequest request) => highlight?.Invoke(request);

    public void ClearHighlights() => clearHighlights?.Invoke();

    public Task OpenReplaceAsync(string query) => openReplace(query);
}

public interface IFindPanelPages
{
    void Show(ISidePanelHost panel);

    string LastQuery => string.Empty;
}

public sealed class FindPanelPages(PulseOffice.Localization.ITextCatalog texts, IFindPanelSource source) : IFindPanelPages
{
    public const string Key = "find";

    public string LastQuery { get; private set; } = string.Empty;

    public void Show(ISidePanelHost panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (panel.Pages.Contains(Key)) panel.Unregister(Key);
        panel.Register(new SidePanelPage(Key, () => new FindPanelView(source, texts, initialQuery: LastQuery, queryChanged: query => LastQuery = query)));
        panel.Show(Key);
    }
}
