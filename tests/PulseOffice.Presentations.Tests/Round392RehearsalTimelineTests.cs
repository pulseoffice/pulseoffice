using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round392RehearsalTimelineTests
{
    [Fact]
    public void A_slide_shown_twice_keeps_the_time_of_both_visits()
    {
        var timeline = new RehearsalTimeline();

        timeline.Record("s1", 3000);
        timeline.Record("s3", 1000);
        timeline.Record("s1", 1000);

        Assert.Equal(4000, timeline.Times["s1"]);
        Assert.Equal(5000, timeline.TotalMs);
    }
}
