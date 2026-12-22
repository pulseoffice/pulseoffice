using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round357NotificationOriginTests
{
    [Fact]
    public void A_notification_remembers_the_window_it_was_posted_from()
    {
        var origin = new Origin { Current = "second window" };
        using var center = new NotificationCenter(TimeProvider.System, origin);

        center.Post(new Notification("saved", NotificationSeverity.Success));
        origin.Current = "main window";
        center.Post(new Notification("other", NotificationSeverity.Success) { Origin = "explicit" });

        Assert.Equal(new object?[] { "second window", "explicit" }, center.Visible.Select(entry => entry.Notification.Origin));
    }

    private sealed class Origin : INotificationOrigin
    {
        public object? Current { get; set; }
    }
}
