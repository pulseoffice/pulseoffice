using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.Shell;

public sealed class FocusedNotificationOrigin(Func<IShellWindowFocus> focus) : INotificationOrigin
{
    public object? Current => focus().Current;
}
