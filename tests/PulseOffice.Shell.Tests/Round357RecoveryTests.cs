using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round357RecoveryTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulse-run-357").FullName;

    [Fact]
    public void Recovery_data_is_due_soon_after_the_first_change_and_then_once_a_period_while_changes_continue()
    {
        var schedule = new RecoverySchedule();
        var document = new object();
        var start = DateTimeOffset.UnixEpoch;
        var period = TimeSpan.FromMinutes(1);

        schedule.Changed(document, start);
        Assert.False(schedule.Due(document, start.AddSeconds(1), period));
        Assert.True(schedule.Due(document, start + RecoverySchedule.FirstDelay, period));

        schedule.Written(document, start.AddSeconds(5));
        Assert.False(schedule.Due(document, start.AddMinutes(5), period));

        schedule.Changed(document, start.AddSeconds(10));
        Assert.False(schedule.Due(document, start.AddSeconds(30), period));
        Assert.True(schedule.Due(document, start.AddSeconds(65), period));
    }

    [Fact]
    public void A_run_that_did_not_end_cleanly_is_reported_by_the_next_one()
    {
        var path = Path.Combine(_folder, "running.marker");
        var first = new FileRunMarker(path, NullLogger<FileRunMarker>.Instance);
        first.Begin();
        Assert.False(first.PreviousRunCrashed);

        var afterCrash = new FileRunMarker(path, NullLogger<FileRunMarker>.Instance);
        afterCrash.Begin();
        Assert.True(afterCrash.PreviousRunCrashed);
        afterCrash.End();

        var afterCleanExit = new FileRunMarker(path, NullLogger<FileRunMarker>.Instance);
        afterCleanExit.Begin();
        Assert.False(afterCleanExit.PreviousRunCrashed);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
