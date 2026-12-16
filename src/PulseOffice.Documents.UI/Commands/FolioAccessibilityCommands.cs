using PulseOffice.Documents.Accessibility;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioAccessibilityMonitor
{
    bool Enabled { get; set; }
}

public sealed class FolioAccessibilityMonitor(IActiveFolioContext context, IAccessibilityAudit audit, IStatusBarService status, ITextCatalog texts) : IFolioAccessibilityMonitor
{
    private const string Segment = "folio.accessibility";

    private FolioEditor? _watched;
    private bool _pending;

    public bool Enabled
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (value)
            {
                context.Changed += OnContext;
                Watch();
                Refresh();
            }
            else
            {
                context.Changed -= OnContext;
                Unwatch();
                status.Remove(Segment);
            }
        }
    }

    private void OnContext(object? sender, EventArgs e)
    {
        Watch();
        Refresh();
    }

    private void Watch()
    {
        Unwatch();
        _watched = context.Target?.Editor;
        if (_watched is not null) _watched.Document.Changed += OnDocument;
    }

    private void Unwatch()
    {
        if (_watched is not null) _watched.Document.Changed -= OnDocument;
        _watched = null;
    }

    private void OnDocument(object? sender, EventArgs e)
    {
        if (_pending) return;
        _pending = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _pending = false;
            Refresh();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void Refresh()
    {
        if (!Enabled) return;
        if (_watched is not { } editor)
        {
            status.Remove(Segment);
            return;
        }
        var count = audit.Check(editor.Document).Count;
        status.Register(Segment, StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Documents).Text = texts.Format("folio.accessibility.count", count);
    }
}

public sealed class FolioAccessibilityCommands(
    IActiveFolioContext context,
    IFolioAccessibilityMonitor monitor,
    IListPanels panels,
    PulseOffice.Documents.UI.Panels.FolioAccessibilitySource source) : FolioCommandSet(context)
{
    public const string PageKey = "accessibility";

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Viewing("folio.tools.accessibilityCheck") with
        {
            Surface = CommandSurface.Advanced,
            Execute = (_, _) =>
            {
                panels.Show(PageKey, () => source);
                return Task.CompletedTask;
            },
        },
        Viewing("folio.tools.accessibilityOnline") with
        {
            Surface = CommandSurface.Advanced,
            CheckedWhen = _ => monitor.Enabled,
            Execute = (_, _) =>
            {
                monitor.Enabled = !monitor.Enabled;
                return Task.CompletedTask;
            },
        },
    ];
}
