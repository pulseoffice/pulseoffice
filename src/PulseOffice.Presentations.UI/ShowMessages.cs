using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Icons;

namespace PulseOffice.Presentations.UI;

public interface IShowMessages
{
    bool IsBlocking { get; }

    Control Over(Control stage);

    void Open(Func<bool> inFront);

    Task WhileAsync(Func<Task> work);

    void Close();
}

public interface IShowMessagesFactory
{
    IShowMessages Create();
}

public sealed class ShowMessagesFactory(
    IDialogHostFactory hosts, IForegroundDialogs foreground, INotificationCenter notifications, IIconCatalog icons, ITextCatalog texts) : IShowMessagesFactory
{
    public IShowMessages Create() => new ShowMessages(hosts.Create(), foreground, notifications, icons, texts);
}

public sealed class ShowMessages(
    DialogHost host, IForegroundDialogs foreground, INotificationCenter notifications, IIconCatalog icons, ITextCatalog texts)
    : IShowMessages, INotificationActionRunner
{
    private readonly HashSet<long> _earlier = [.. notifications.Visible.Select(entry => entry.Id)];
    private IDisposable? _surface;
    private Func<bool> _inFront = () => false;
    private int _working;

    public bool IsBlocking => host.IsDialogOpen;

    public Control Over(Control stage)
    {
        host.Content = stage;
        return new Panel { Children = { host, new NotificationToastHost(notifications, icons, texts, this, shows: Concerns) } };
    }

    public void Open(Func<bool> inFront)
    {
        _inFront = inFront ?? throw new ArgumentNullException(nameof(inFront));
        _surface ??= foreground.Enter(host, IsInFront);
    }

    public async Task WhileAsync(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        _working++;
        try
        {
            await work().ConfigureAwait(true);
        }
        finally
        {
            _working--;
        }
    }

    public void Close()
    {
        _surface?.Dispose();
        _surface = null;
        while (host.IsDialogOpen)
        {
            var top = host.TopDialogTitle;
            host.Close(null);
            if (host.IsDialogOpen && host.TopDialogTitle == top) break;
        }
        host.Release();
    }

    public void Run(NotificationAction action)
    {
    }

    private bool IsInFront() => _working > 0 || _inFront();

    private bool Concerns(NotificationEntry entry) =>
        !_earlier.Contains(entry.Id)
        && entry.Notification is { Action: null, Severity: NotificationSeverity.Warning or NotificationSeverity.Error }
        && IsInFront();
}
