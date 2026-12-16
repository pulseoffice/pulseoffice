namespace PulseOffice.Documents.UI.Editing;

internal sealed class FolioObjectPicks
{
    private readonly List<string> _ids = [];

    public string? Primary => _ids.Count > 0 ? _ids[0] : null;

    public IReadOnlyList<string> All => [.. _ids];

    public bool IsOnly(string? id) => Primary == id && _ids.Count <= 1;

    public void Only(string? id)
    {
        _ids.Clear();
        if (id is not null) _ids.Add(id);
    }

    public void Toggle(string id)
    {
        if (!_ids.Remove(id)) _ids.Add(id);
    }

    public void Keep(Func<string, bool> present) => _ids.RemoveAll(id => !present(id));
}
