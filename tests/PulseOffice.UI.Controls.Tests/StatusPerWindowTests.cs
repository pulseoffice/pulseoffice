using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class StatusPerWindowTests
{
    [Fact]
    public void A_window_records_a_value_it_writes_even_when_another_writer_already_set_it()
    {
        var time = new ManualTime();
        var status = new StatusBarService(time, new NotificationCenter(time), new NotificationHistory(time));
        var page = status.Register("page", StatusSegmentKind.Contextual);
        var window = new object();
        var changes = 0;
        using (status.WritingFor(window))
        {
            page.Text = "Page 1";
            page.IsVisible = false;
        }
        using (status.WritingFor(null)) page.IsVisible = true;
        Assert.False(status.IsShownIn(window, page));

        status.Changed += (_, _) => changes++;
        using (status.WritingFor(window)) page.IsVisible = true;

        Assert.True(status.IsShownIn(window, page));
        Assert.Equal("Page 1", status.StateIn(window, page).Text);
        Assert.Equal(1, changes);
        using (status.WritingFor(window)) page.IsVisible = true;
        Assert.Equal(1, changes);
    }
}
