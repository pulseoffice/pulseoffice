namespace PulseOffice.Documents.UI.Editing;

public sealed class FolioVisitedLinks
{
    private readonly HashSet<string> _visited = new(StringComparer.Ordinal);

    public event EventHandler? Changed;

    public bool Contains(string link) => _visited.Contains(link);

    public void Visit(string link)
    {
        if (_visited.Add(link)) Changed?.Invoke(this, EventArgs.Empty);
    }

    public PulseOffice.Documents.UI.Rendering.PageMarks Apply(PulseOffice.Documents.UI.Rendering.PageMarks marks, TextDocument document)
    {
        if (_visited.Count == 0) return marks;
        var ink = document.Styles.Character.Find(PulseOffice.Documents.Styles.DefaultStyleNames.VisitedInternetLink)?.Character.Color ?? PulseOffice.Documents.Styles.DefaultLinkCharacter.VisitedColor;
        return marks with { LinkInk = run => run.Hyperlink is { Length: > 0 } link && run.Field == PulseOffice.Text.Rich.TextFieldKind.None && _visited.Contains(link) ? ink : null };
    }
}
