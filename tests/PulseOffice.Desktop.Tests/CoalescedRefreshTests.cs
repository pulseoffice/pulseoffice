using Avalonia.Threading;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CoalescedRefreshTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_burst_of_requests_refreshes_once_and_nothing_runs_after_stop() => headless.Session.Dispatch(() =>
    {
        var runs = 0;
        var refresh = new CoalescedRefresh(() => runs++);

        refresh.Request();
        refresh.Request();
        refresh.Request();
        Dispatcher.UIThread.RunJobs();
        refresh.Request();
        refresh.Stop();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, runs);
    }, TestContext.Current.CancellationToken);
}
