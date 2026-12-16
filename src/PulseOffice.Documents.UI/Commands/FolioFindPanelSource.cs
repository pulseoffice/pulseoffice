using PulseOffice.UI.Controls.Search;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioFindPanelSource(FolioFindCommands commands) : IFindPanelSource
{
    public IFindReplaceTarget? Target() => commands.Target();

    public void Highlight(FindRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        commands.Highlight(commands.Target(withFormats: false)?.QueryOf(request));
    }

    public void ClearHighlights() => commands.Highlight(null);
}
