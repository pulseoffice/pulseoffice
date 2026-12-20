using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public interface IRangeLinkProbe
{
    ModuleKind Module { get; }

    string UpdateCommand { get; }

    bool HasRangeLinks(object model);
}

public sealed class RangeLinksOnOpen(IDocumentWorkspace workspace, IEnumerable<IRangeLinkProbe> probes, IStatusBarService status, ITextCatalog texts)
{
    private bool _started;

    public void Start()
    {
        if (_started) return;
        _started = true;
        workspace.DocumentOpened += (_, document) => Apply(document);
    }

    public void Apply(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.IsLoading || document.Model is not { } model) return;
        if (probes.FirstOrDefault(probe => probe.Module == document.Module && probe.HasRangeLinks(model)) is not { } found) return;
        status.Report(texts["links.range.ask"], NotificationSeverity.Info, new CommandNotificationAction(found.UpdateCommand, "links.range.askUpdate"));
    }
}
