using System.Runtime.CompilerServices;
using Avalonia.Controls;
using PulseOffice.UI.Controls.History;

namespace PulseOffice.Shell;

public sealed class WindowHistoryTimelines(IHistoryTimeline focused) : IHistoryTimelines
{
    private readonly ConditionalWeakTable<IDocumentWorkspace, WorkspaceHistoryTimeline> _known = [];

    public IHistoryTimeline For(Control owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return TopLevel.GetTopLevel(owner) is IShellWindowScopeOwner window
            ? _known.GetValue(window.Scope.Workspace, workspace => new WorkspaceHistoryTimeline(workspace))
            : focused;
    }
}
