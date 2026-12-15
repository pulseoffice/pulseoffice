using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class StatusBarFreezeTests
{
    [Fact]
    public Task A_bar_whose_window_lost_focus_keeps_its_own_segments() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var time = new ManualTime();
        var status = new StatusBarService(time, new NotificationCenter(time), new NotificationHistory(time));
        var bar = new StatusBarView(status);
        var window = new Window { Width = 400, Height = 100, Content = bar };
        window.Show();
        var segment = status.Register("folio.page", StatusSegmentKind.Contextual);
        segment.Text = "Pagina 1 di 2";
        Dispatcher.UIThread.RunJobs();

        bar.IsFrozen = true;
        segment.Text = "Diapositiva 1 di 4";
        Dispatcher.UIThread.RunJobs();

        var texts = bar.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        Assert.Contains("Pagina 1 di 2", texts);
        Assert.DoesNotContain("Diapositiva 1 di 4", texts);
        window.Close();
    }, CancellationToken.None);
}
